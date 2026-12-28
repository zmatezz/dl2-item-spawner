using System;
using System.Collections.Generic;
using System.Globalization;

namespace DL2ItemSpawner
{
    public static class Localization
    {
        public static readonly string[] SupportedCodes = { "en-US", "pt-BR", "es-ES" };
        public static string CurrentCode { get; private set; }

        private static readonly Dictionary<string, Dictionary<string, string>> Tables =
            new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase)
            {
                { "en-US", BuildEnglish() },
                { "pt-BR", BuildPortuguese() },
                { "es-ES", BuildSpanish() }
            };

        static Localization()
        {
            CurrentCode = "en-US";
        }

        public static string DetectSystemLanguage()
        {
            try
            {
                string ui = CultureInfo.CurrentUICulture.Name.ToLowerInvariant();
                if (ui.StartsWith("pt")) return "pt-BR";
                if (ui.StartsWith("es")) return "es-ES";
                if (ui.StartsWith("en")) return "en-US";
            }
            catch { }
            return null;
        }

        public static bool SetLanguage(string code)
        {
            if (string.IsNullOrEmpty(code) || !Tables.ContainsKey(code))
            {
                CurrentCode = "en-US";
                return false;
            }
            CurrentCode = code;
            return true;
        }

        public static string ShortLabel(string code)
        {
            switch (code)
            {
                case "pt-BR": return "PT";
                case "es-ES": return "ES";
                default: return "EN";
            }
        }

        public static string T(string key)
        {
            Dictionary<string, string> table;
            string val;
            if (Tables.TryGetValue(CurrentCode, out table) && table.TryGetValue(key, out val))
                return val;
            if (Tables["en-US"].TryGetValue(key, out val))
                return val;
            return key;
        }

        public static string CategoryName(string categoryKey)
        {
            return T("cat_" + categoryKey.ToLowerInvariant().Replace(" & ", "_").Replace(" ", "_"));
        }

        public static string RarityName(string rarityKey)
        {
            return T("rar_" + rarityKey.ToLowerInvariant());
        }

        public static string SortName(string sortKey)
        {
            return T("sort_" + sortKey.ToLowerInvariant());
        }

        private static Dictionary<string, string> BuildEnglish()
        {
            return new Dictionary<string, string>
            {
                { "tab_items", "Items" },
                { "tab_armor_sets", "Armor Sets ({0})" },
                { "btn_attach", "Attach" },
                { "btn_detach", "Detach" },
                { "btn_run_admin", "Run as Admin" },
                { "status_disconnected", "Disconnected" },
                { "status_scanning", "Scanning..." },
                { "status_not_attached", "Not Attached" },
                { "status_attached_pid", "PID {0}" },
                { "status_detached", "Detached" },
                { "status_game_closed", "Dying Light 2 closed" },
                { "status_ready", "Ready. Open Dying Light 2 and click Attach." },
                { "pak_loaded", "data0.pak ({0:N0} items)" },
                { "pak_loaded_icons", "data0.pak ({0:N0} items, {1:N0} icons)" },
                { "list_only", "List only" },
                { "tip_card_view", "Card view" },
                { "tip_requires_pak", "Requires data0.pak" },
                { "tip_language", "Change language" },
                { "tip_sort_dir", "Toggle ascending / descending" },
                { "categories", "CATEGORIES" },
                { "cat_all", "All" },
                { "cat_favorites", "Favorites" },
                { "cat_weapons", "Weapons" },
                { "cat_firearms", "Firearms" },
                { "cat_craftplans", "Craftplans" },
                { "cat_throwables", "Throwables" },
                { "cat_ammo_bullets", "Ammo & Bullets" },
                { "cat_potions_boosters", "Potions & Boosters" },
                { "cat_mods_charms", "Mods & Charms" },
                { "cat_outfits_gear", "Outfits & Gear" },
                { "cat_collectables", "Collectables" },
                { "cat_valuables", "Valuables" },
                { "cat_quest_events", "Quest & Events" },
                { "cat_tower_raid", "Tower Raid" },
                { "cat_other", "Other" },
                { "rar_all", "All" },
                { "rar_base", "Base" },
                { "rar_exotic", "Exotic" },
                { "rar_legendary", "Legendary" },
                { "rar_artifact", "Artifact" },
                { "rar_unique", "Unique" },
                { "rar_rare", "Rare" },
                { "rar_uncommon", "Uncommon" },
                { "rar_common", "Common" },
                { "sort_default", "Default" },
                { "sort_name", "Name" },
                { "sort_rarity", "Rarity" },
                { "sort_tier", "Tier" },
                { "sort_durability", "Durability" },
                { "sort_price", "Price" },
                { "sort_stack", "Stack" },
                { "search_items", "Search items..." },
                { "search_armor", "Search armor sets..." },
                { "sort_prefix", "Sort: " },
                { "sort_by", "SORT BY" },
                { "view_cards", "Cards" },
                { "view_list", "List" },
                { "items_count", "{0:N0} items" },
                { "armor_count", "{0} armor sets" },
                { "select_item", "Select an item" },
                { "dbl_click_tip", "Double-click any item to spawn" },
                { "internal_id", "INTERNAL ID" },
                { "quantity", "QUANTITY" },
                { "destination", "DESTINATION" },
                { "dest_inventory", "Inventory" },
                { "dest_stash", "Stash" },
                { "btn_spawn", "Spawn Item" },
                { "btn_spawn_set", "Spawn Full Set" },
                { "btn_spawn_set_cnt", "Spawn Full Set ({0} pcs)" },
                { "btn_fav", "Fav" },
                { "btn_unfav", "Unfav" },
                { "btn_copy", "Copy" },
                { "btn_queue", "+ Queue" },
                { "spawn_queue", "SPAWN QUEUE" },
                { "btn_spawn_all", "Spawn All" },
                { "btn_remove", "Remove" },
                { "btn_clear", "Clear" },
                { "stat_dur", "DUR" },
                { "stat_price", "PRICE" },
                { "stat_stack", "STACK" },
                { "stat_rank", "RANK" },
                { "last_qty", "LAST QTY" },
                { "last_dur", "LAST DUR" },
                { "last_price", "LAST PRICE" },
                { "selected_set", "SELECTED ARMOR SET" },
                { "select_set", "Select a set" },
                { "select_set_tip", "Choose a set on the left to spawn all pieces." },
                { "log_copied", "Copied ID to clipboard" },
                { "log_queued", "Queued {0}x {1}" },
                { "log_favorited", "Favorited: {0}" },
                { "log_unfavorited", "Unfavorited: {0}" },
                { "log_not_attached", "Not attached. Click Attach first." },
                { "log_select_piece", "Select at least one armor piece." },
                { "log_queue_done", "Queue finished: {0}/{1} spawned" },
                { "log_set_done", "Armor set '{0}': {1}/{2} spawned" },
                { "splash_looking", "Looking for Dying Light 2 game files" },
                { "splash_searching", "Searching for data0.pak..." },
                { "splash_reading", "Reading {0} ({1}/{2})" },
                { "splash_loaded", "Loaded {0:N0} items from data0.pak" },
                { "splash_missing", "data0.pak was not found. Pick it manually for item stats, or open the plain ID list." },
                { "splash_browse", "Browse data0.pak..." },
                { "splash_list_only", "Open ID List Only" },
                { "lang_modal_title", "Choose your language" },
                { "lang_modal_sub", "Your system language isn't supported yet. Pick one below:" },
                { "tour_skip", "Skip" },
                { "tour_back", "Back" },
                { "tour_next", "Next" },
                { "tour_done", "Done" },
                { "tour_help_tip", "Show quick tour" },
                { "tour_1_title", "1. Connect to the game" },
                { "tour_1_body", "Open Dying Light 2, load your save, and click Attach here to connect safely." },
                { "tour_2_title", "2. Filter by category" },
                { "tour_2_body", "Use the sidebar to jump straight to Weapons, Firearms, Craftplans, Outfits, or your Favorites." },
                { "tour_3_title", "3. Search and sort" },
                { "tour_3_body", "Search by name or internal ID. Click Sort to pick a field, and use the arrow to flip ascending or descending." },
                { "tour_4_title", "4. Pick an item" },
                { "tour_4_body", "Click an item to inspect its details, or double-click to spawn it immediately." },
                { "tour_5_title", "5. Spawn or queue items" },
                { "tour_5_body", "Set the quantity, choose Inventory or Stash, and click Spawn Item. You can also queue multiple items at once." }
            };
        }

        private static Dictionary<string, string> BuildPortuguese()
        {
            return new Dictionary<string, string>
            {
                { "tab_items", "Itens" },
                { "tab_armor_sets", "Sets ({0})" },
                { "btn_attach", "Conectar" },
                { "btn_detach", "Desconectar" },
                { "btn_run_admin", "Abrir como Admin" },
                { "status_disconnected", "Desconectado" },
                { "status_scanning", "Buscando..." },
                { "status_not_attached", "Não conectado" },
                { "status_attached_pid", "PID {0}" },
                { "status_detached", "Desconectado" },
                { "status_game_closed", "Dying Light 2 foi fechado" },
                { "status_ready", "Pronto. Abra o Dying Light 2 e clique em Conectar." },
                { "pak_loaded", "data0.pak ({0:N0} itens)" },
                { "pak_loaded_icons", "data0.pak ({0:N0} itens, {1:N0} ícones)" },
                { "list_only", "Só lista" },
                { "tip_card_view", "Visualização em cards" },
                { "tip_requires_pak", "Requer data0.pak" },
                { "tip_language", "Trocar idioma" },
                { "tip_sort_dir", "Inverter crescente / decrescente" },
                { "categories", "CATEGORIAS" },
                { "cat_all", "Todos" },
                { "cat_favorites", "Favoritos" },
                { "cat_weapons", "Armas" },
                { "cat_firearms", "Armas de Fogo" },
                { "cat_craftplans", "Projetos" },
                { "cat_throwables", "Arremessáveis" },
                { "cat_ammo_bullets", "Munição" },
                { "cat_potions_boosters", "Poções e Boosters" },
                { "cat_mods_charms", "Mods e Pingentes" },
                { "cat_outfits_gear", "Roupas e Equip." },
                { "cat_collectables", "Colecionáveis" },
                { "cat_valuables", "Valiosos" },
                { "cat_quest_events", "Missões e Eventos" },
                { "cat_tower_raid", "Tower Raid" },
                { "cat_other", "Outros" },
                { "rar_all", "Todos" },
                { "rar_base", "Base" },
                { "rar_exotic", "Exótico" },
                { "rar_legendary", "Lendário" },
                { "rar_artifact", "Artefato" },
                { "rar_unique", "Único" },
                { "rar_rare", "Raro" },
                { "rar_uncommon", "Incomum" },
                { "rar_common", "Comum" },
                { "sort_default", "Padrão" },
                { "sort_name", "Nome" },
                { "sort_rarity", "Raridade" },
                { "sort_tier", "Tier" },
                { "sort_durability", "Durabilidade" },
                { "sort_price", "Preço" },
                { "sort_stack", "Stack" },
                { "search_items", "Buscar itens..." },
                { "search_armor", "Buscar sets de armadura..." },
                { "sort_prefix", "Ordenar: " },
                { "sort_by", "ORDENAR POR" },
                { "view_cards", "Cards" },
                { "view_list", "Lista" },
                { "items_count", "{0:N0} itens" },
                { "armor_count", "{0} sets" },
                { "select_item", "Selecione um item" },
                { "dbl_click_tip", "Duplo clique para adicionar" },
                { "internal_id", "ID INTERNO" },
                { "quantity", "QUANTIDADE" },
                { "destination", "DESTINO" },
                { "dest_inventory", "Inventário" },
                { "dest_stash", "Baú (Stash)" },
                { "btn_spawn", "Adicionar Item" },
                { "btn_spawn_set", "Adicionar Set" },
                { "btn_spawn_set_cnt", "Adicionar Set ({0} pçs)" },
                { "btn_fav", "Fav" },
                { "btn_unfav", "Desfav" },
                { "btn_copy", "Copiar" },
                { "btn_queue", "+ Fila" },
                { "spawn_queue", "FILA DE SPAWN" },
                { "btn_spawn_all", "Spawnar Todos" },
                { "btn_remove", "Remover" },
                { "btn_clear", "Limpar" },
                { "stat_dur", "DUR" },
                { "stat_price", "PREÇO" },
                { "stat_stack", "STACK" },
                { "stat_rank", "RANK" },
                { "last_qty", "ÚLT. QTD" },
                { "last_dur", "ÚLT. DUR" },
                { "last_price", "ÚLT. PREÇO" },
                { "selected_set", "SET SELECIONADO" },
                { "select_set", "Selecione um set" },
                { "select_set_tip", "Escolha um set à esquerda para adicionar todas as peças." },
                { "log_copied", "ID copiado para a área de transferência" },
                { "log_queued", "Na fila: {0}x {1}" },
                { "log_favorited", "Favoritado: {0}" },
                { "log_unfavorited", "Removido dos favoritos: {0}" },
                { "log_not_attached", "Não conectado. Clique em Conectar primeiro." },
                { "log_select_piece", "Selecione pelo menos uma peça." },
                { "log_queue_done", "Fila concluída: {0}/{1} adicionados" },
                { "log_set_done", "Set '{0}': {1}/{2} adicionados" },
                { "splash_looking", "Procurando arquivos do Dying Light 2" },
                { "splash_searching", "Buscando data0.pak..." },
                { "splash_reading", "Lendo {0} ({1}/{2})" },
                { "splash_loaded", "{0:N0} itens carregados do data0.pak" },
                { "splash_missing", "data0.pak não foi encontrado. Selecione manualmente para ver stats, ou abra só a lista de IDs." },
                { "splash_browse", "Selecionar data0.pak..." },
                { "splash_list_only", "Abrir só lista de IDs" },
                { "lang_modal_title", "Escolha seu idioma" },
                { "lang_modal_sub", "Seu idioma do sistema ainda não tem suporte. Escolha um abaixo:" },
                { "tour_skip", "Pular" },
                { "tour_back", "Voltar" },
                { "tour_next", "Próximo" },
                { "tour_done", "Concluir" },
                { "tour_help_tip", "Ver tutorial rápido" },
                { "tour_1_title", "1. Conecte ao jogo" },
                { "tour_1_body", "Abra o Dying Light 2, carregue seu save e clique em Conectar aqui em cima." },
                { "tour_2_title", "2. Filtre por categoria" },
                { "tour_2_body", "Use a barra lateral para ir direto em Armas, Projetos, Roupas ou Favoritos." },
                { "tour_3_title", "3. Busque e ordene" },
                { "tour_3_body", "Busque pelo nome ou ID. Clique em Ordenar para escolher o campo e na seta para inverter crescente ou decrescente." },
                { "tour_4_title", "4. Escolha um item" },
                { "tour_4_body", "Clique para ver os detalhes, ou dê duplo clique para adicionar direto no jogo." },
                { "tour_5_title", "5. Adicione ou enfileire" },
                { "tour_5_body", "Defina a quantidade, escolha Inventário ou Baú e clique em Adicionar Item. Você também pode montar uma fila." }
            };
        }

        private static Dictionary<string, string> BuildSpanish()
        {
            return new Dictionary<string, string>
            {
                { "tab_items", "Objetos" },
                { "tab_armor_sets", "Sets ({0})" },
                { "btn_attach", "Conectar" },
                { "btn_detach", "Desconectar" },
                { "btn_run_admin", "Ejecutar como Admin" },
                { "status_disconnected", "Desconectado" },
                { "status_scanning", "Buscando..." },
                { "status_not_attached", "Sin conexión" },
                { "status_attached_pid", "PID {0}" },
                { "status_detached", "Desconectado" },
                { "status_game_closed", "Dying Light 2 se cerró" },
                { "status_ready", "Listo. Abre Dying Light 2 y pulsa Conectar." },
                { "pak_loaded", "data0.pak ({0:N0} objetos)" },
                { "pak_loaded_icons", "data0.pak ({0:N0} objetos, {1:N0} iconos)" },
                { "list_only", "Solo lista" },
                { "tip_card_view", "Vista de tarjetas" },
                { "tip_requires_pak", "Requiere data0.pak" },
                { "tip_language", "Cambiar idioma" },
                { "tip_sort_dir", "Invertir ascendente / descendente" },
                { "categories", "CATEGORÍAS" },
                { "cat_all", "Todos" },
                { "cat_favorites", "Favoritos" },
                { "cat_weapons", "Armas" },
                { "cat_firearms", "Armas de Fuego" },
                { "cat_craftplans", "Planos" },
                { "cat_throwables", "Arrojadizos" },
                { "cat_ammo_bullets", "Munición" },
                { "cat_potions_boosters", "Pociones" },
                { "cat_mods_charms", "Mods y Dijes" },
                { "cat_outfits_gear", "Trajes y Equipo" },
                { "cat_collectables", "Coleccionables" },
                { "cat_valuables", "Valiosos" },
                { "cat_quest_events", "Misiones y Eventos" },
                { "cat_tower_raid", "Tower Raid" },
                { "cat_other", "Otros" },
                { "rar_all", "Todos" },
                { "rar_base", "Base" },
                { "rar_exotic", "Exótico" },
                { "rar_legendary", "Legendario" },
                { "rar_artifact", "Artefacto" },
                { "rar_unique", "Único" },
                { "rar_rare", "Raro" },
                { "rar_uncommon", "Poco común" },
                { "rar_common", "Común" },
                { "sort_default", "Por defecto" },
                { "sort_name", "Nombre" },
                { "sort_rarity", "Rareza" },
                { "sort_tier", "Tier" },
                { "sort_durability", "Durabilidad" },
                { "sort_price", "Precio" },
                { "sort_stack", "Stack" },
                { "search_items", "Buscar objetos..." },
                { "search_armor", "Buscar sets de armadura..." },
                { "sort_prefix", "Ordenar: " },
                { "sort_by", "ORDENAR POR" },
                { "view_cards", "Tarjetas" },
                { "view_list", "Lista" },
                { "items_count", "{0:N0} objetos" },
                { "armor_count", "{0} sets" },
                { "select_item", "Selecciona un objeto" },
                { "dbl_click_tip", "Doble clic para añadir" },
                { "internal_id", "ID INTERNO" },
                { "quantity", "CANTIDAD" },
                { "destination", "DESTINO" },
                { "dest_inventory", "Inventario" },
                { "dest_stash", "Alijo (Stash)" },
                { "btn_spawn", "Añadir Objeto" },
                { "btn_spawn_set", "Añadir Set" },
                { "btn_spawn_set_cnt", "Añadir Set ({0} pzas)" },
                { "btn_fav", "Fav" },
                { "btn_unfav", "Quitar" },
                { "btn_copy", "Copiar" },
                { "btn_queue", "+ Cola" },
                { "spawn_queue", "COLA" },
                { "btn_spawn_all", "Añadir Todo" },
                { "btn_remove", "Quitar" },
                { "btn_clear", "Limpiar" },
                { "stat_dur", "DUR" },
                { "stat_price", "PRECIO" },
                { "stat_stack", "STACK" },
                { "stat_rank", "RANK" },
                { "last_qty", "ÚLT. CANT" },
                { "last_dur", "ÚLT. DUR" },
                { "last_price", "ÚLT. PRECIO" },
                { "selected_set", "SET SELECCIONADO" },
                { "select_set", "Selecciona un set" },
                { "select_set_tip", "Elige un set a la izquierda para añadir todas las piezas." },
                { "log_copied", "ID copiado al portapapeles" },
                { "log_queued", "En cola: {0}x {1}" },
                { "log_favorited", "Favorito: {0}" },
                { "log_unfavorited", "Quitado de favoritos: {0}" },
                { "log_not_attached", "Sin conexión. Pulsa Conectar primero." },
                { "log_select_piece", "Selecciona al menos una pieza." },
                { "log_queue_done", "Cola terminada: {0}/{1} añadidos" },
                { "log_set_done", "Set '{0}': {1}/{2} añadidos" },
                { "splash_looking", "Buscando archivos de Dying Light 2" },
                { "splash_searching", "Buscando data0.pak..." },
                { "splash_reading", "Leyendo {0} ({1}/{2})" },
                { "splash_loaded", "{0:N0} objetos cargados desde data0.pak" },
                { "splash_missing", "No se encontró data0.pak. Elígelo manualmente o abre solo la lista de IDs." },
                { "splash_browse", "Buscar data0.pak..." },
                { "splash_list_only", "Solo lista de IDs" },
                { "lang_modal_title", "Elige tu idioma" },
                { "lang_modal_sub", "Tu idioma del sistema no está disponible. Elige uno:" },
                { "tour_skip", "Omitir" },
                { "tour_back", "Atrás" },
                { "tour_next", "Siguiente" },
                { "tour_done", "Listo" },
                { "tour_help_tip", "Ver tutorial rápido" },
                { "tour_1_title", "1. Conecta al juego" },
                { "tour_1_body", "Abre Dying Light 2, carga tu partida y pulsa Conectar aquí." },
                { "tour_2_title", "2. Filtra por categoría" },
                { "tour_2_body", "Usa la barra lateral para ir directo a Armas, Planos, Trajes o Favoritos." },
                { "tour_3_title", "3. Busca y ordena" },
                { "tour_3_body", "Busca por nombre o ID. Pulsa Ordenar para elegir el campo y la flecha para invertir el orden." },
                { "tour_4_title", "4. Elige un objeto" },
                { "tour_4_body", "Haz clic para ver sus detalles o doble clic para añadirlo al instante." },
                { "tour_5_title", "5. Añade o pon en cola" },
                { "tour_5_body", "Ajusta la cantidad, elige Inventario o Alijo y pulsa Añadir Objeto." }
            };
        }
    }
}
