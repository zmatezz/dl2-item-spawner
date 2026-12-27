# DL2 Item Spawner

![Windows x64](https://img.shields.io/badge/platform-Windows%20x64-0078D4?style=flat-square)
![.NET Framework](https://img.shields.io/badge/.NET%20Framework-4.x%20(native)-512BD4?style=flat-square)
![Portable](https://img.shields.io/badge/portable-~151%20KB-F5A623?style=flat-square)
![License](https://img.shields.io/badge/license-MIT-2ECC71?style=flat-square)

Um **Item Spawner portable** (executável único `.exe` de ~151 KB, zero instalação) para **Dying Light 2**, replicando o script **Spawn Item** da *DL2 Cheat Table Workstation* com todos os **14.562 IDs internos** de itens embutidos.

> **Download:** baixe o `DL2ItemSpawner.exe` diretamente na aba **[Releases](https://github.com/zmatezz/dl2-item-spawner/releases/latest)**.

---

## Recursos

| Recurso | Descrição |
| --- | --- |
| **100% Portable** | Executável único `x64` (~151 KB) sem instalador ou dependências extras |
| **14.562 IDs embutidos** | Lista completa comprimida em GZip (57 KB) dentro do próprio `.exe` |
| **Busca instantânea** | Filtro multi-termo em tempo real com lista virtualizada (sem travamentos) |
| **Categorias automáticas** | `Weapons`, `Firearms`, `Craftplans`, `Throwables`, `Ammo & Bullets`, `Potions & Boosters`, `Mods & Charms`, `Outfits & Gear`, `Collectables`, `Valuables`, `Quest & Events`, `Tower Raid` e `Other` |
| **Favoritos persistentes** | Salvos em `dl2_favorites.txt` ao lado do `.exe` (fallback para `%AppData%` se a pasta for somente leitura) |
| **Inventory & Stash** | Escolha entre **Inventory (`0x0C`)** e **Stash (`0x03`)** com presets de quantidade (`1` a `999`) |
| **Spawn Queue** | Enfileire múltiplos itens e spawne todos em sequência com **Spawn All** |
| **Last Spawned Viewer** | Exibe `Amount`, `Durability` e `Price` lidos diretamente da estrutura `InventoryItem` |
| **Hook seguro na main thread** | Injeção em `LevelDI::ManageLevel` com alinhamento de pilha x64 (16 bytes), checagem de ponteiros nulos e restauração limpa dos bytes originais ao desconectar/fechar |

---

## Como usar

1. Baixe `DL2ItemSpawner.exe` em **[Releases](https://github.com/zmatezz/dl2-item-spawner/releases/latest)**.
2. Abra o **Dying Light 2** e carregue seu save.
3. Execute o `DL2ItemSpawner.exe` e clique em **Attach to Game**.
   - Se o jogo estiver rodando como Administrador e aparecer *Access denied*, use o botão **Restart as Admin**.
4. Pesquise pelo item (ex.: `katana legend`) ou digite/cole um ID customizado no campo à direita.
5. Defina a **quantidade** e o destino (**Inventory** ou **Stash**).
6. Clique em **SPAWN ITEM** (ou dê **duplo-clique** no item da lista).

> **Aviso:** use apenas em **single-player / offline**. O app não modifica arquivos de save diretamente — ele apenas chama as funções internas do jogo em memória e restaura os bytes originais ao sair.

---

## Estrutura do projeto

```text
dl2-item-spawner/
├── .github/workflows/release.yml   # Build & Release automático no GitHub Actions
├── resources/
│   ├── app.ico                     # Ícone do executável
│   ├── app.manifest                # Manifesto DPI-aware / asInvoker
│   └── items.txt.gz                # 14.562 IDs internos comprimidos
├── src/
│   ├── AobScanner.cs               # Scanner de assinaturas AOB em memória
│   ├── ItemDatabase.cs             # Banco de itens, categorias e favoritos
│   ├── MainWindow.cs               # Interface WPF dark mode
│   ├── NativeMethods.cs            # P/Invoke Win32 (RPM/WPM/VirtualAllocEx/etc.)
│   ├── Program.cs                  # Ponto de entrada
│   ├── SpawnerEngine.cs            # Motor de hooks e shellcode x64
│   └── Theme.cs                    # ResourceDictionary dark mode
└── build.ps1                       # Compila com csc.exe nativo do Windows
```

---

## Imagens reais dos itens (opcional)

O app lê os metadados (`Condition`, `Price`, `MaxStackCount`, `Rank`, `Color`, `HudIcon`) direto do `data0.pak` do jogo instalado. As texturas dos ícones ficam em `ph\work\data_platform\pc\assets\gui_common_pc.rpack`.

Se você extrair esse `.rpack` para PNG/JPG usando uma ferramenta da comunidade (ex.: [RenaissancePack](https://github.com/MrMemes20/RenaissancePack---A-Dying-Light-RPack-Extractor-and-Repacker) ou *Texture Extraction and Injection Tools* no Nexus Mods), basta colocar os arquivos em uma pasta chamada `icons\` ao lado do `DL2ItemSpawner.exe`. O app detecta e exibe as imagens automaticamente nos cards, no painel lateral e nos `Armor Sets`.

## Recompilar localmente

Requer apenas Windows 10/11 (`.NET Framework 4.x` já vem instalado):

```powershell
.\build.ps1
```

O executável é gerado em `dist\DL2ItemSpawner.exe`.

### Publicar uma nova Release automática

Basta criar e enviar uma tag `v*`:

```powershell
git tag v1.0.1
git push origin v1.0.1
```

O workflow `.github/workflows/release.yml` compila o `.exe` em `windows-latest` e publica a Release automaticamente com o binário anexado.

---

## Créditos

- Assinaturas AOB e lógica original de spawn baseadas na **DL2 Cheat Table Workstation** (Synsteric).
- Lista de IDs internos de Dying Light 2.

## Licença

Distribuído sob a licença [MIT](LICENSE).
