using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace DL2ItemSpawner
{
    public enum SpawnResultStatus
    {
        Success = 1,
        ItemNotFound = 2,
        PlayerNotLoaded = 3,
        Timeout = 4,
        NotAttached = 5,
        Error = 6
    }

    public struct LastSpawnedInfo
    {
        public int Amount;
        public float Durability;
        public int Price;
        public bool Valid;
    }

    public sealed class SpawnOutcome
    {
        public SpawnResultStatus Status { get; set; }
        public string Message { get; set; }
        public LastSpawnedInfo Info { get; set; }
    }

    /// <summary>
    /// Tiny x64 byte emitter with label fixups for building hook trampolines.
    /// </summary>
    internal sealed class CodeEmitter
    {
        private readonly MemoryStream _ms = new MemoryStream();
        private readonly Dictionary<string, int> _labels = new Dictionary<string, int>();
        private readonly List<Fixup> _fixups = new List<Fixup>();

        private struct Fixup
        {
            public int PatchOffset;
            public int NextIpOffset;
            public string Label;
        }

        public long BaseAddress { get; private set; }
        public int Position { get { return (int)_ms.Position; } }

        public CodeEmitter(long baseAddress)
        {
            BaseAddress = baseAddress;
        }

        public void Mark(string label)
        {
            _labels[label] = Position;
        }

        public void Emit(params byte[] bytes)
        {
            _ms.Write(bytes, 0, bytes.Length);
        }

        public void EmitInt32(int value)
        {
            Emit(BitConverter.GetBytes(value));
        }

        public void EmitInt64(long value)
        {
            Emit(BitConverter.GetBytes(value));
        }

        // mov rax, imm64
        public void MovRaxImm64(long imm) { Emit(0x48, 0xB8); EmitInt64(imm); }
        // mov rcx, imm64
        public void MovRcxImm64(long imm) { Emit(0x48, 0xB9); EmitInt64(imm); }
        // mov r8, imm64
        public void MovR8Imm64(long imm) { Emit(0x49, 0xB8); EmitInt64(imm); }

        // jmp rel32 to absolute target
        public void JmpAbsNear(long targetAddr)
        {
            long nextIp = BaseAddress + Position + 5;
            long rel = targetAddr - nextIp;
            if (rel < int.MinValue || rel > int.MaxValue)
                throw new InvalidOperationException("Target address out of rel32 range.");
            Emit(0xE9);
            EmitInt32((int)rel);
        }

        // je rel32 to absolute target
        public void JeAbsNear(long targetAddr)
        {
            long nextIp = BaseAddress + Position + 6;
            long rel = targetAddr - nextIp;
            if (rel < int.MinValue || rel > int.MaxValue)
                throw new InvalidOperationException("Target address out of rel32 range.");
            Emit(0x0F, 0x84);
            EmitInt32((int)rel);
        }

        // jmp label (rel32)
        public void Jmp(string label)
        {
            Emit(0xE9);
            int patch = Position;
            EmitInt32(0);
            _fixups.Add(new Fixup { PatchOffset = patch, NextIpOffset = Position, Label = label });
        }

        // jz/je label (rel32)
        public void Je(string label)
        {
            Emit(0x0F, 0x84);
            int patch = Position;
            EmitInt32(0);
            _fixups.Add(new Fixup { PatchOffset = patch, NextIpOffset = Position, Label = label });
        }

        // jne label (rel32)
        public void Jne(string label)
        {
            Emit(0x0F, 0x85);
            int patch = Position;
            EmitInt32(0);
            _fixups.Add(new Fixup { PatchOffset = patch, NextIpOffset = Position, Label = label });
        }

        // cmp byte ptr [rip+disp32], 0
        public void CmpByteRipZero(long targetAddr)
        {
            long nextIp = BaseAddress + Position + 7;
            long rel = targetAddr - nextIp;
            if (rel < int.MinValue || rel > int.MaxValue)
                throw new InvalidOperationException("RIP-relative address out of range.");
            Emit(0x80, 0x3D);
            EmitInt32((int)rel);
            Emit(0x00);
        }

        public byte[] Build()
        {
            byte[] buf = _ms.ToArray();
            foreach (Fixup f in _fixups)
            {
                int target;
                if (!_labels.TryGetValue(f.Label, out target))
                    throw new InvalidOperationException("Missing label: " + f.Label);
                int rel = target - f.NextIpOffset;
                byte[] relBytes = BitConverter.GetBytes(rel);
                Array.Copy(relBytes, 0, buf, f.PatchOffset, 4);
            }
            return buf;
        }
    }

    public sealed class SpawnerEngine : IDisposable
    {
        public const string ProcessName = "DyingLightGame_x64_rwdi";
        public const string ModuleName = "gamedll_ph_x64_rwdi.dll";

        // AOB signatures from DL2 Cheat Table Workstation.CT ([22482] Spawn Item)
        private const string AobWhereToExecute = "48 C7 87 ?? ?? ?? ?? ?? ?? ?? ?? 48 8B 05";
        private const string AobSpawnItem = "44 89 44 24 ?? 55 56 57 41 55";
        private const string AobGetItemDescByName = "E8 ?? ?? ?? ?? 48 BB ?? ?? ?? ?? ?? ?? ?? ?? 48 C7 C6 ?? ?? ?? ?? 49 BE";
        private const string AobGetGameDI = "48 8B 05 ?? ?? ?? ?? C3 CC CC CC CC CC CC CC CC 40 53 48 83 EC ?? 48 8B 49";
        private const string AobInventoryItemCreate = "48 89 5C 24 ?? 57 48 83 EC ?? 48 B8 ?? ?? ?? ?? ?? ?? ?? ?? 66 C7 44 24";
        private const string AobItemManagerInit = "48 89 5C 24 ?? 48 89 74 24 ?? 57 48 83 EC ?? 49 8B D9 49 8B F0";
        private const string AobStashLogic = "84 C0 74 ?? 41 83 FC ?? 75 ?? ?? ?? ?? ?? ?? ??";

        // Remote memory layout offsets (0x2000 bytes allocated near gamedll_ph_x64_rwdi.dll)
        private const int AllocSize = 0x2000;
        private const int OffItemNameStruct = 0x0000; // +0x00 len, +0x04 len, +0x08 chars[248]
        private const int OffItemNameStr = 0x0008;
        private const int MaxItemNameBytes = 246;
        private const int OffItemQuantity = 0x0100;
        private const int OffGatherMode = 0x0104;
        private const int OffFloatNegOne = 0x0108;
        private const int OffLastStatus = 0x010C;
        private const int OffSpawnCounter = 0x0110;
        private const int OffSavedRsp = 0x0118;
        private const int OffFnSpawnItem = 0x0120;
        private const int OffFnGetItemDesc = 0x0128;
        private const int OffPtrGameDI = 0x0130;
        private const int OffFnInvItemCreate = 0x0138;
        private const int OffFnItemMgrInit = 0x0140;
        private const int OffLastItemDesc = 0x0148;
        private const int OffInventoryItem = 0x0200; // 0x200 bytes
        private const int OffFxSaveBuffer = 0x0400;  // 0x200 bytes (16-byte aligned!)
        private const int OffMainCave = 0x0600;
        private const int OffStashCave = 0x0900;

        private IntPtr _hProcess = IntPtr.Zero;
        private int _pid;
        private long _remoteBase;
        private long _hookMainAddr;
        private byte[] _origMainBytes;
        private long _hookStashAddr;
        private byte[] _origStashBytes;
        private bool _disposed;

        public bool IsAttached { get { return _hProcess != IntPtr.Zero && _remoteBase != 0; } }
        public bool StashHookActive { get { return _hookStashAddr != 0; } }
        public int ProcessId { get { return _pid; } }
        public bool AccessDenied { get; private set; }
        public string StatusDetail { get; private set; }

        public bool Attach(out string errorMessage)
        {
            Detach();
            AccessDenied = false;
            errorMessage = null;

            Process[] procs = Process.GetProcessesByName(ProcessName);
            if (procs.Length == 0)
            {
                errorMessage = "Dying Light 2 is not running (" + ProcessName + ".exe).";
                return false;
            }

            Process proc = procs[0];
            _pid = proc.Id;

            try
            {
                _hProcess = NativeMethods.OpenProcess(NativeMethods.PROCESS_ALL_ACCESS_NEEDED, false, _pid);
                if (_hProcess == IntPtr.Zero)
                {
                    int winErr = System.Runtime.InteropServices.Marshal.GetLastWin32Error();
                    if (winErr == 5)
                    {
                        AccessDenied = true;
                        errorMessage = "Access denied. Restart this app as Administrator to attach to Dying Light 2.";
                    }
                    else
                    {
                        errorMessage = "Failed to open game process (Win32 error " + winErr + ").";
                    }
                    return false;
                }

                ProcessModule mod = null;
                foreach (ProcessModule m in proc.Modules)
                {
                    if (string.Equals(m.ModuleName, ModuleName, StringComparison.OrdinalIgnoreCase))
                    {
                        mod = m;
                        break;
                    }
                }

                if (mod == null)
                {
                    errorMessage = "Module " + ModuleName + " not loaded yet. Wait for the game to finish starting.";
                    Detach();
                    return false;
                }

                long modBase = mod.BaseAddress.ToInt64();
                long modSize = mod.ModuleMemorySize;

                // Scan required AOBs
                long whereAddr = ScanSingle(modBase, modSize, AobWhereToExecute, "WhereToExecute_SpawnItem", out errorMessage);
                if (whereAddr == 0) { Detach(); return false; }

                long spawnItemAddr = ScanSingle(modBase, modSize, AobSpawnItem, "SpawnItem", out errorMessage);
                if (spawnItemAddr == 0) { Detach(); return false; }

                long getDescCallAddr = ScanSingle(modBase, modSize, AobGetItemDescByName, "GetItemDescByName", out errorMessage);
                if (getDescCallAddr == 0) { Detach(); return false; }

                long getGameDiAddr = ScanSingle(modBase, modSize, AobGetGameDI, "GetGameDI_PH", out errorMessage);
                if (getGameDiAddr == 0) { Detach(); return false; }

                long invCreateAddr = ScanSingle(modBase, modSize, AobInventoryItemCreate, "InventoryItem::Create", out errorMessage);
                if (invCreateAddr == 0) { Detach(); return false; }

                long initLogicAddr = ScanSingle(modBase, modSize, AobItemManagerInit, "ItemManager::InitializeItemLogic", out errorMessage);
                if (initLogicAddr == 0) { Detach(); return false; }

                // Resolve RIP-relative targets
                int getDescRel = NativeMethods.ReadInt32(_hProcess, getDescCallAddr + 1);
                long fnGetItemDesc = getDescCallAddr + getDescRel + 5;

                int gameDiRel = NativeMethods.ReadInt32(_hProcess, getGameDiAddr + 3);
                long ptrGameDI = getGameDiAddr + gameDiRel + 7;

                // Allocate executable block near hook site (within +/-1.5 GB for rel32 jmp)
                _remoteBase = NativeMethods.AllocNear(_hProcess, whereAddr, AllocSize);
                if (_remoteBase == 0)
                {
                    errorMessage = "Could not allocate near executable memory inside the game process.";
                    Detach();
                    return false;
                }

                // Zero initialize block & write constants / function pointers
                NativeMethods.WriteBytes(_hProcess, _remoteBase, new byte[AllocSize]);
                NativeMethods.WriteBytes(_hProcess, _remoteBase + OffItemQuantity, BitConverter.GetBytes(1));
                NativeMethods.WriteBytes(_hProcess, _remoteBase + OffGatherMode, BitConverter.GetBytes(0x0C));
                NativeMethods.WriteBytes(_hProcess, _remoteBase + OffFloatNegOne, BitConverter.GetBytes(-1.0f));
                NativeMethods.WriteBytes(_hProcess, _remoteBase + OffFnSpawnItem, BitConverter.GetBytes(spawnItemAddr));
                NativeMethods.WriteBytes(_hProcess, _remoteBase + OffFnGetItemDesc, BitConverter.GetBytes(fnGetItemDesc));
                NativeMethods.WriteBytes(_hProcess, _remoteBase + OffPtrGameDI, BitConverter.GetBytes(ptrGameDI));
                NativeMethods.WriteBytes(_hProcess, _remoteBase + OffFnInvItemCreate, BitConverter.GetBytes(invCreateAddr));
                NativeMethods.WriteBytes(_hProcess, _remoteBase + OffFnItemMgrInit, BitConverter.GetBytes(initLogicAddr));

                // Save original 11 bytes at WhereToExecute_SpawnItem:
                // 48 C7 87 disp32 imm32 (mov qword ptr [rdi+disp32], imm32)
                _origMainBytes = NativeMethods.ReadBytes(_hProcess, whereAddr, 11);
                if (_origMainBytes == null)
                {
                    errorMessage = "Failed to read original bytes at hook location.";
                    Detach();
                    return false;
                }
                _hookMainAddr = whereAddr;

                // Emit main hook shellcode
                byte[] mainCode = BuildMainShellcode(_remoteBase + OffMainCave, _remoteBase, _hookMainAddr + 11, _origMainBytes);
                if (!NativeMethods.WriteBytes(_hProcess, _remoteBase + OffMainCave, mainCode))
                {
                    errorMessage = "Failed to write spawner shellcode.";
                    Detach();
                    return false;
                }
                NativeMethods.FlushInstructionCache(_hProcess, new IntPtr(_remoteBase + OffMainCave), new UIntPtr((uint)mainCode.Length));

                // Install main hook (jmp rel32 + 6 nops = 11 bytes)
                byte[] mainPatch = BuildRel32JumpPatch(_hookMainAddr, _remoteBase + OffMainCave, 11);
                if (!NativeMethods.WriteProtectedBytes(_hProcess, _hookMainAddr, mainPatch))
                {
                    errorMessage = "Failed to install main hook patch.";
                    Detach();
                    return false;
                }

                // Install optional Stash hook (allows GatherMode == 3 -> Stash)
                TryInstallStashHook(modBase, modSize);

                StatusDetail = StashHookActive
                    ? "Attached • Inventory & Stash ready"
                    : "Attached • Inventory ready (Stash signature changed in this game patch)";
                return true;
            }
            catch (Win32Exception ex)
            {
                if (ex.NativeErrorCode == 5)
                    AccessDenied = true;
                errorMessage = "Win32 error attaching to game: " + ex.Message;
                Detach();
                return false;
            }
            catch (Exception ex)
            {
                errorMessage = "Error attaching to game: " + ex.Message;
                Detach();
                return false;
            }
        }

        private void TryInstallStashHook(long modBase, long modSize)
        {
            List<long> matches = AobScanner.ScanModule(_hProcess, modBase, modSize, AobStashLogic, 2);
            if (matches.Count != 1)
                return;

            long stashAddr = matches[0];
            // Original: test al, al (84 C0) [2] + je rel8 (74 xx) [2] + cmp r12d, imm8 (41 83 FC xx) [4] = 8 bytes
            byte[] orig = NativeMethods.ReadBytes(_hProcess, stashAddr, 8);
            if (orig == null || orig[0] != 0x84 || orig[1] != 0xC0 || orig[2] != 0x74 || orig[4] != 0x41 || orig[5] != 0x83 || orig[6] != 0xFC)
                return;

            sbyte rel8 = unchecked((sbyte)orig[3]);
            long jeTarget = (stashAddr + 2) + 2 + rel8;
            long returnAddr = stashAddr + 8;

            long caveAddr = _remoteBase + OffStashCave;
            // Verify rel32 jumps to/from cave are in range
            if (Math.Abs(caveAddr - stashAddr) > 0x70000000L || Math.Abs(jeTarget - caveAddr) > 0x70000000L)
                return;

            var e = new CodeEmitter(caveAddr);
            // cmp r13d, 3
            e.Emit(0x41, 0x83, 0xFD, 0x03);
            // jne code2
            e.Jne("code2");
            // cmp eax, eax  (sets ZF=1)
            e.Emit(0x39, 0xC0);
            // jmp jumpToJump
            e.Jmp("jumpToJump");

            e.Mark("code2");
            // test al, al
            e.Emit(0x84, 0xC0);

            e.Mark("jumpToJump");
            // je jeTarget (rel32!)
            e.JeAbsNear(jeTarget);
            // cmp r12d, imm8 (original bytes 4..7)
            e.Emit(orig[4], orig[5], orig[6], orig[7]);
            // jmp returnAddr
            e.JmpAbsNear(returnAddr);

            byte[] code = e.Build();
            if (!NativeMethods.WriteBytes(_hProcess, caveAddr, code))
                return;
            NativeMethods.FlushInstructionCache(_hProcess, new IntPtr(caveAddr), new UIntPtr((uint)code.Length));

            byte[] patch = BuildRel32JumpPatch(stashAddr, caveAddr, 8);
            if (!NativeMethods.WriteProtectedBytes(_hProcess, stashAddr, patch))
                return;

            _hookStashAddr = stashAddr;
            _origStashBytes = orig;
        }

        private long ScanSingle(long modBase, long modSize, string pattern, string label, out string error)
        {
            error = null;
            List<long> hits = AobScanner.ScanModule(_hProcess, modBase, modSize, pattern, 2);
            if (hits.Count == 0)
            {
                error = "Signature not found for " + label + ". The game version may differ from the Cheat Table.";
                return 0;
            }
            if (hits.Count > 1)
            {
                error = "Signature for " + label + " is not unique (" + hits.Count + "+ matches).";
                return 0;
            }
            return hits[0];
        }

        private static byte[] BuildRel32JumpPatch(long fromAddr, long toAddr, int totalLength)
        {
            byte[] patch = new byte[totalLength];
            for (int i = 0; i < totalLength; i++)
                patch[i] = 0x90; // NOP
            int rel = checked((int)(toAddr - (fromAddr + 5)));
            patch[0] = 0xE9;
            Array.Copy(BitConverter.GetBytes(rel), 0, patch, 1, 4);
            return patch;
        }

        private static byte[] BuildMainShellcode(long caveAddr, long baseAddr, long returnAddr, byte[] origBytes)
        {
            long addrItemNameStr = baseAddr + OffItemNameStr;
            long addrItemQty = baseAddr + OffItemQuantity;
            long addrGatherMode = baseAddr + OffGatherMode;
            long addrFloatNegOne = baseAddr + OffFloatNegOne;
            long addrLastStatus = baseAddr + OffLastStatus;
            long addrSpawnCounter = baseAddr + OffSpawnCounter;
            long addrSavedRsp = baseAddr + OffSavedRsp;
            long addrFnSpawnItem = baseAddr + OffFnSpawnItem;
            long addrFnGetItemDesc = baseAddr + OffFnGetItemDesc;
            long addrPtrGameDI = baseAddr + OffPtrGameDI;
            long addrFnInvCreate = baseAddr + OffFnInvItemCreate;
            long addrFnItemMgrInit = baseAddr + OffFnItemMgrInit;
            long addrLastItemDesc = baseAddr + OffLastItemDesc;
            long addrInvItem = baseAddr + OffInventoryItem;
            long addrFxSave = baseAddr + OffFxSaveBuffer;

            var e = new CodeEmitter(caveAddr);

            // Fast path: if first byte of ItemName+8 == 0, jump directly to original code
            e.CmpByteRipZero(addrItemNameStr);
            e.Je("code");

            // Save all volatile & non-volatile GPRs + RFLAGS
            e.Emit(0x50);       // push rax
            e.Emit(0x53);       // push rbx
            e.Emit(0x51);       // push rcx
            e.Emit(0x52);       // push rdx
            e.Emit(0x56);       // push rsi
            e.Emit(0x57);       // push rdi
            e.Emit(0x41, 0x50); // push r8
            e.Emit(0x41, 0x51); // push r9
            e.Emit(0x41, 0x52); // push r10
            e.Emit(0x41, 0x53); // push r11
            e.Emit(0x41, 0x54); // push r12
            e.Emit(0x41, 0x55); // push r13
            e.Emit(0x41, 0x56); // push r14
            e.Emit(0x41, 0x57); // push r15
            e.Emit(0x9C);       // pushfq

            // Save original RSP, align RSP to 16 bytes, reserve 0x40 bytes (shadow + stack args)
            e.MovRaxImm64(addrSavedRsp);
            e.Emit(0x48, 0x89, 0x20);       // mov [rax], rsp
            e.Emit(0x48, 0x83, 0xE4, 0xF0); // and rsp, -16
            e.Emit(0x48, 0x83, 0xEC, 0x40); // sub rsp, 0x40

            // Save FPU/SSE state into 16-byte aligned buffer
            e.MovRaxImm64(addrFxSave);
            e.Emit(0x0F, 0xAE, 0x00);       // fxsave [rax]

            // 1. GetItemDescByName(ItemName+8, 1, -1.0f)
            e.MovRcxImm64(addrItemNameStr);
            e.Emit(0xBA, 0x01, 0x00, 0x00, 0x00); // mov edx, 1
            e.MovRaxImm64(addrFloatNegOne);
            e.Emit(0xF3, 0x0F, 0x10, 0x10);       // movss xmm2, [rax]
            e.MovRaxImm64(addrFnGetItemDesc);
            e.Emit(0x48, 0x8B, 0x00);             // mov rax, [rax]
            e.Emit(0xFF, 0xD0);                   // call rax

            e.Emit(0x48, 0x85, 0xC0);             // test rax, rax
            e.Je("item_not_found");
            e.Emit(0x49, 0x89, 0xC5);             // mov r13, rax
            e.MovRaxImm64(addrLastItemDesc);
            e.Emit(0x4C, 0x89, 0x28);             // mov [rax], r13

            // 2. Resolve PlayerDI_PH safely with null checks:
            //    [[[[*GAMEDI_PH] + 0x8] + 0x3F8] + 0x20] + 0x160
            e.MovRaxImm64(addrPtrGameDI);
            e.Emit(0x4C, 0x8B, 0x30);             // mov r14, [rax]
            e.Emit(0x4D, 0x85, 0xF6);             // test r14, r14
            e.Je("player_not_loaded");

            e.Emit(0x49, 0x8B, 0x0E);             // mov rcx, [r14]
            e.Emit(0x48, 0x85, 0xC9);             // test rcx, rcx
            e.Je("player_not_loaded");

            e.Emit(0x48, 0x8B, 0x49, 0x08);       // mov rcx, [rcx+0x8]
            e.Emit(0x48, 0x85, 0xC9);             // test rcx, rcx
            e.Je("player_not_loaded");

            e.Emit(0x48, 0x8B, 0x89);             // mov rcx, [rcx+0x3F8]
            e.EmitInt32(0x3F8);
            e.Emit(0x48, 0x85, 0xC9);             // test rcx, rcx
            e.Je("player_not_loaded");

            e.Emit(0x48, 0x8B, 0x49, 0x20);       // mov rcx, [rcx+0x20]
            e.Emit(0x48, 0x85, 0xC9);             // test rcx, rcx
            e.Je("player_not_loaded");

            e.Emit(0x4C, 0x8B, 0xA1);             // mov r12, [rcx+0x160]
            e.EmitInt32(0x160);
            e.Emit(0x4D, 0x85, 0xE4);             // test r12, r12
            e.Je("player_not_loaded");

            // 3. InventoryItem::Create(InventoryItem)
            e.MovRcxImm64(addrInvItem);
            e.MovRaxImm64(addrFnInvCreate);
            e.Emit(0x48, 0x8B, 0x00);             // mov rax, [rax]
            e.Emit(0xFF, 0xD0);                   // call rax

            // 4. ItemManager::InitializeItemLogic(rcx, r13, InventoryItem, 0, 0, 0, -1)
            e.Emit(0x4C, 0x89, 0xEA);             // mov rdx, r13
            e.MovR8Imm64(addrInvItem);
            e.Emit(0x45, 0x31, 0xC9);             // xor r9d, r9d
            e.Emit(0x48, 0xC7, 0x44, 0x24, 0x20, 0x00, 0x00, 0x00, 0x00); // mov qword ptr [rsp+20], 0
            e.Emit(0xC7, 0x44, 0x24, 0x28, 0x00, 0x00, 0x00, 0x00);       // mov dword ptr [rsp+28], 0
            e.Emit(0xC7, 0x44, 0x24, 0x30, 0xFF, 0xFF, 0xFF, 0xFF);       // mov dword ptr [rsp+30], -1
            e.MovRaxImm64(addrFnItemMgrInit);
            e.Emit(0x48, 0x8B, 0x00);             // mov rax, [rax]
            e.Emit(0xFF, 0xD0);                   // call rax

            // 5. PlayerDI_PH::InternalAddItem(r12, InventoryItem, gatherMode, 0, 0, 0, 0)
            e.Emit(0x4C, 0x89, 0xE1);             // mov rcx, r12
            e.Emit(0x48, 0xBA); e.EmitInt64(addrInvItem); // mov rdx, InventoryItem
            e.MovRaxImm64(addrItemQty);
            e.Emit(0x44, 0x8B, 0x08);             // mov r9d, [rax]
            e.Emit(0x44, 0x89, 0x0A);             // mov [rdx], r9d
            e.MovRaxImm64(addrGatherMode);
            e.Emit(0x44, 0x8B, 0x00);             // mov r8d, [rax]
            e.Emit(0x45, 0x31, 0xC9);             // xor r9d, r9d
            e.Emit(0xC7, 0x44, 0x24, 0x20, 0x00, 0x00, 0x00, 0x00); // mov dword ptr [rsp+20], 0
            e.Emit(0x48, 0xC7, 0x44, 0x24, 0x28, 0x00, 0x00, 0x00, 0x00); // mov qword ptr [rsp+28], 0
            e.Emit(0xC6, 0x44, 0x24, 0x30, 0x00); // mov byte ptr [rsp+30], 0
            e.MovRaxImm64(addrFnSpawnItem);
            e.Emit(0x48, 0x8B, 0x00);             // mov rax, [rax]
            e.Emit(0xFF, 0xD0);                   // call rax

            // Mark success & increment counter
            e.MovRaxImm64(addrLastStatus);
            e.Emit(0xC7, 0x00, 0x01, 0x00, 0x00, 0x00); // mov dword ptr [rax], 1
            e.MovRaxImm64(addrSpawnCounter);
            e.Emit(0xFF, 0x00);                         // inc dword ptr [rax]
            e.Jmp("cleanup");

            e.Mark("item_not_found");
            e.MovRaxImm64(addrLastStatus);
            e.Emit(0xC7, 0x00, 0x02, 0x00, 0x00, 0x00); // mov dword ptr [rax], 2
            e.Jmp("cleanup");

            e.Mark("player_not_loaded");
            e.MovRaxImm64(addrLastStatus);
            e.Emit(0xC7, 0x00, 0x03, 0x00, 0x00, 0x00); // mov dword ptr [rax], 3

            e.Mark("cleanup");
            // Signal completion by clearing first byte of ItemName+8
            e.MovRaxImm64(addrItemNameStr);
            e.Emit(0xC6, 0x00, 0x00);             // mov byte ptr [rax], 0

            // Restore FPU/SSE state & original RSP
            e.MovRaxImm64(addrFxSave);
            e.Emit(0x0F, 0xAE, 0x08);             // fxrstor [rax]
            e.MovRaxImm64(addrSavedRsp);
            e.Emit(0x48, 0x8B, 0x20);             // mov rsp, [rax]

            // Restore RFLAGS & GPRs
            e.Emit(0x9D);       // popfq
            e.Emit(0x41, 0x5F); // pop r15
            e.Emit(0x41, 0x5E); // pop r14
            e.Emit(0x41, 0x5D); // pop r13
            e.Emit(0x41, 0x5C); // pop r12
            e.Emit(0x41, 0x5B); // pop r11
            e.Emit(0x41, 0x5A); // pop r10
            e.Emit(0x41, 0x59); // pop r9
            e.Emit(0x41, 0x58); // pop r8
            e.Emit(0x5F);       // pop rdi
            e.Emit(0x5E);       // pop rsi
            e.Emit(0x5A);       // pop rdx
            e.Emit(0x59);       // pop rcx
            e.Emit(0x5B);       // pop rbx
            e.Emit(0x58);       // pop rax

            e.Mark("code");
            // Execute original instruction verbatim (11 bytes, position-independent)
            e.Emit(origBytes);
            // Jump back to WhereToExecute_SpawnItem + 11
            e.JmpAbsNear(returnAddr);

            return e.Build();
        }

        public bool IsProcessAlive()
        {
            if (_pid == 0)
                return false;
            try
            {
                Process p = Process.GetProcessById(_pid);
                return !p.HasExited;
            }
            catch
            {
                return false;
            }
        }

        public Task<SpawnOutcome> SpawnAsync(string itemName, int quantity, bool sendToStash)
        {
            return Task.Run(() => SpawnInternal(itemName, quantity, sendToStash));
        }

        private SpawnOutcome SpawnInternal(string itemName, int quantity, bool sendToStash)
        {
            if (!IsAttached)
            {
                return new SpawnOutcome
                {
                    Status = SpawnResultStatus.NotAttached,
                    Message = "Not attached to Dying Light 2."
                };
            }

            if (!IsProcessAlive())
            {
                Detach();
                return new SpawnOutcome
                {
                    Status = SpawnResultStatus.NotAttached,
                    Message = "Dying Light 2 process closed."
                };
            }

            if (string.IsNullOrWhiteSpace(itemName))
            {
                return new SpawnOutcome
                {
                    Status = SpawnResultStatus.Error,
                    Message = "Item name cannot be empty."
                };
            }

            if (sendToStash && !StashHookActive)
            {
                return new SpawnOutcome
                {
                    Status = SpawnResultStatus.Error,
                    Message = "Stash hook is unavailable on this game version. Switch destination to Inventory."
                };
            }

            byte[] ascii = Encoding.ASCII.GetBytes(itemName.Trim());
            if (ascii.Length > MaxItemNameBytes)
            {
                return new SpawnOutcome
                {
                    Status = SpawnResultStatus.Error,
                    Message = "Item name is too long (" + ascii.Length + " bytes)."
                };
            }

            if (quantity < 1) quantity = 1;

            // Reset status to 0
            NativeMethods.WriteBytes(_hProcess, _remoteBase + OffLastStatus, BitConverter.GetBytes(0));
            // Write quantity and gather mode (0x0C = Inventory, 0x03 = Stash)
            NativeMethods.WriteBytes(_hProcess, _remoteBase + OffItemQuantity, BitConverter.GetBytes(quantity));
            NativeMethods.WriteBytes(_hProcess, _remoteBase + OffGatherMode, BitConverter.GetBytes(sendToStash ? 0x03 : 0x0C));

            // Write ItemName struct length fields first, then trigger by writing the ASCII string
            byte[] header = new byte[8];
            Array.Copy(BitConverter.GetBytes(ascii.Length), 0, header, 0, 4);
            Array.Copy(BitConverter.GetBytes(ascii.Length), 0, header, 4, 4);
            NativeMethods.WriteBytes(_hProcess, _remoteBase + OffItemNameStruct, header);

            // Clear old string tail first (keeping first byte 0), then write full string
            byte[] payload = new byte[ascii.Length + 1];
            Array.Copy(ascii, 0, payload, 0, ascii.Length);
            payload[ascii.Length] = 0;
            if (!NativeMethods.WriteBytes(_hProcess, _remoteBase + OffItemNameStr, payload))
            {
                return new SpawnOutcome
                {
                    Status = SpawnResultStatus.Error,
                    Message = "Failed to write item name to game memory."
                };
            }

            // Wait for ManageLevel hook on game main thread to clear ItemName+8[0]
            Stopwatch sw = Stopwatch.StartNew();
            while (sw.ElapsedMilliseconds < 4000)
            {
                byte flag = NativeMethods.ReadByte(_hProcess, _remoteBase + OffItemNameStr);
                if (flag == 0)
                {
                    int statusCode = NativeMethods.ReadInt32(_hProcess, _remoteBase + OffLastStatus);
                    switch (statusCode)
                    {
                        case 1:
                            return new SpawnOutcome
                            {
                                Status = SpawnResultStatus.Success,
                                Message = string.Format("Spawned {0}x {1} → {2}", quantity, itemName.Trim(), sendToStash ? "Stash" : "Inventory"),
                                Info = ReadLastSpawnedInfo()
                            };
                        case 2:
                            return new SpawnOutcome
                            {
                                Status = SpawnResultStatus.ItemNotFound,
                                Message = "Item ID not recognized by the game: " + itemName.Trim()
                            };
                        case 3:
                            return new SpawnOutcome
                            {
                                Status = SpawnResultStatus.PlayerNotLoaded,
                                Message = "Player not loaded yet. Load into your save and try again."
                            };
                        default:
                            return new SpawnOutcome
                            {
                                Status = SpawnResultStatus.Error,
                                Message = "Unexpected status from hook (" + statusCode + ")."
                            };
                    }
                }
                Thread.Sleep(15);
            }

            // Clear trigger so it doesn't fire unexpectedly later
            NativeMethods.WriteBytes(_hProcess, _remoteBase + OffItemNameStr, new byte[] { 0 });
            return new SpawnOutcome
            {
                Status = SpawnResultStatus.Timeout,
                Message = "Timed out waiting for game tick. Make sure you are in-game (not paused/minimized)."
            };
        }

        public LastSpawnedInfo ReadLastSpawnedInfo()
        {
            if (!IsAttached)
                return new LastSpawnedInfo { Valid = false };

            long inv = _remoteBase + OffInventoryItem;
            int amount = NativeMethods.ReadInt32(_hProcess, inv);
            float durability = NativeMethods.ReadFloat(_hProcess, inv + 0xE8);

            // Price pointer chain from CT: InventoryItem+30+8 -> +188
            int price = 0;
            long p1 = NativeMethods.ReadInt64(_hProcess, inv + 0x38);
            if (p1 != 0)
                price = NativeMethods.ReadInt32(_hProcess, p1 + 0x188);

            return new LastSpawnedInfo
            {
                Amount = amount,
                Durability = durability,
                Price = price,
                Valid = true
            };
        }

        public void Detach()
        {
            if (_hProcess != IntPtr.Zero)
            {
                try
                {
                    if (IsProcessAlive())
                    {
                        // Restore Stash hook first
                        if (_hookStashAddr != 0 && _origStashBytes != null)
                        {
                            NativeMethods.WriteProtectedBytes(_hProcess, _hookStashAddr, _origStashBytes);
                        }

                        // Restore main hook
                        if (_hookMainAddr != 0 && _origMainBytes != null)
                        {
                            NativeMethods.WriteProtectedBytes(_hProcess, _hookMainAddr, _origMainBytes);
                        }

                        // Give game thread a brief moment to exit any active cave call before freeing memory
                        if (_remoteBase != 0)
                        {
                            Thread.Sleep(60);
                            NativeMethods.VirtualFreeEx(_hProcess, new IntPtr(_remoteBase), UIntPtr.Zero, NativeMethods.MEM_RELEASE);
                        }
                    }
                }
                catch
                {
                    // Process may have exited mid-detach
                }
                finally
                {
                    NativeMethods.CloseHandle(_hProcess);
                    _hProcess = IntPtr.Zero;
                }
            }

            _pid = 0;
            _remoteBase = 0;
            _hookMainAddr = 0;
            _origMainBytes = null;
            _hookStashAddr = 0;
            _origStashBytes = null;
            StatusDetail = null;
        }

        public void Dispose()
        {
            if (!_disposed)
            {
                _disposed = true;
                Detach();
            }
        }
    }
}
