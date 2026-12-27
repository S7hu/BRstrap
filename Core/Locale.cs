using System;

namespace BRStrap.Core
{
    public static class Locale
    {
        public const string Portuguese = "pt";
        public const string English = "en";
        public const string Spanish = "es";

        private static string _current = Portuguese;

        public static string Current { get { return _current; } }

        public static event Action Changed;

        public static void Set(string language)
        {
            string next = Normalize(language);
            if (next.Length == 0) next = Portuguese;
            if (string.Equals(_current, next, StringComparison.Ordinal)) return;
            _current = next;
            Action changed = Changed;
            if (changed != null) changed();
        }

        public static string Normalize(string language)
        {
            if (string.IsNullOrEmpty(language)) return string.Empty;
            string value = language.Trim().ToLowerInvariant();
            if (value == Portuguese || value == "pt-br" || value == "portugues" || value == "portugu\u00EAs")
                return Portuguese;
            if (value == English || value == "en-us" || value == "ingles" || value == "ingl\u00EAs")
                return English;
            if (value == Spanish || value == "es-es" || value == "espanol" || value == "espa\u00F1ol")
                return Spanish;
            return string.Empty;
        }

        public static bool IsSupported(string language)
        {
            return Normalize(language).Length > 0;
        }

        public static string LanguageName(string language)
        {
            switch (Normalize(language))
            {
                case English: return "English";
                case Spanish: return "Espa\u00F1ol";
                default: return "Portugu\u00EAs";
            }
        }

        public static string T(string key)
        {
            if (key == null) return string.Empty;
            switch (_current)
            {
                case English: return EnglishValue(key);
                case Spanish: return SpanishValue(key);
                default: return PortugueseValue(key);
            }
        }

        // Inline translations: L("portugues", "English", "espanol").
        // Empty translations fall back to PT.
        public static string L(string pt, string en, string es)
        {
            switch (_current)
            {
                case English: return string.IsNullOrEmpty(en) ? pt : en;
                case Spanish: return string.IsNullOrEmpty(es)
                    ? (string.IsNullOrEmpty(en) ? pt : en) : es;
                default: return pt;
            }
        }

        private static string PortugueseValue(string key)
        {
            switch (key)
            {
                case "nav.home": return "In\u00EDcio";
                case "nav.flags": return "FastFlags";
                case "nav.presets": return "Presets";
                case "nav.customization": return "Customiza\u00E7\u00E3o";
                case "nav.logs": return "Logs";
                case "nav.assistant": return "IA";
                case "nav.update": return "Atualizar";
                case "nav.support": return "Suporte";
                case "nav.settings": return "Configura\u00E7\u00F5es";
                case "nav.group.overview": return "VIS\u00C3O GERAL";
                case "nav.group.configure": return "CONFIGURAR";
                case "nav.group.tools": return "FERRAMENTAS";
                case "nav.group.help": return "AJUDA";
                case "nav.group.system": return "SISTEMA";

                case "home.subtitle": return "FastFlags e desempenho \u2014 central de controle";
                case "home.open_roblox": return "Abrir Roblox";
                case "home.language.title": return "Idioma";
                case "home.language.subtitle": return "Escolha o idioma da interface";
                case "home.language.pt": return "Portugu\u00EAs";
                case "home.language.en": return "Ingl\u00EAs";
                case "home.language.es": return "Espanhol";
                case "home.language.changed": return "Idioma alterado para {0}.";
                case "home.status.checking": return "verificando";
                case "home.cards.loaded_flags": return "flags carregadas";
                case "home.cards.current_set": return "no conjunto atual";
                case "home.cards.roblox": return "roblox";
                case "home.cards.offsets": return "offsets";
                case "home.cards.applied": return "aplicadas";
                case "home.cards.never": return "nenhuma aplica\u00E7\u00E3o ainda";
                case "home.cards.no_client": return "Sem cliente";
                case "home.cards.roblox_not_installed": return "Roblox n\u00E3o instalado";
                case "home.cards.roblox_running": return "Roblox em execu\u00E7\u00E3o";
                case "home.cards.roblox_closed": return "Roblox fechado";
                case "home.cards.catalog_external": return "arquivo externo";
                case "home.cards.catalog_embedded": return "cat\u00E1logo embutido";
                case "home.cards.in_memory": return "de {0} na mem\u00F3ria";
                case "home.quick.title": return "ACESSO R\u00C1PIDO";
                case "home.quick.hint": return "tudo em um s\u00F3 lugar";
                case "home.quick.flags": return "FastFlags";
                case "home.quick.flags.sub": return "editor, tabela e importa\u00E7\u00E3o";
                case "home.quick.presets": return "Presets";
                case "home.quick.presets.sub": return "conjuntos salvos em disco";
                case "home.quick.logs": return "Logs";
                case "home.quick.logs.sub": return "eventos e hist\u00F3rico ao vivo";
                case "home.quick.settings": return "Configura\u00E7\u00F5es";
                case "home.quick.settings.sub": return "vers\u00F5es, caminhos e backups";
                case "home.actions.reapply": return "Reaplicar";
                case "home.actions.open_roblox_folder": return "Abrir pasta do Roblox";
                case "home.actions.copy_diagnostic": return "Copiar diagn\u00F3stico";
                case "home.actions.apply_flags": return "Aplicar flags";
                case "home.actions.open_flags_editor": return "Editor de flags";
                case "home.auto_reapply.title": return "AUTO-REAPPLY";
                case "home.auto_reapply.sub": return "reaplica enquanto o Roblox estiver aberto";
                case "home.auto.on_interval": return "Ligado, a cada {0} s";
                case "home.auto.off": return "Desligado";
                case "home.auto.on_log": return "auto-reapply ligado";
                case "home.auto.off_log": return "auto-reapply desligado";
                case "home.auto_launch.sub": return "aplica as flags ao abrir o Roblox";
                case "home.auto_launch.on_log": return "aplicar ao abrir ligado";
                case "home.auto_launch.off_log": return "aplicar ao abrir desligado";
                case "home.cap.invalid": return "framerate cap inválido: 0 para desligar, ou 15 ou mais";
                case "home.cap.disabled_log": return "framerate cap desligado: GlobalBasicSettings restaurado";
                case "home.cap.set_log": return "framerate cap definido em {0}";
                case "home.cap.set_no_clamp": return " (sem clamp de 240: flags de FPS + GlobalBasicSettings)";
                case "home.cap.restart_suffix": return " \u2014 reinicie o Roblox para aplicar o novo teto";
                case "home.cap.restart_suffix_short": return " \u2014 reinicie o Roblox";
                case "home.fps.title": return "FRAMERATE CAP (FPS)";
                case "home.fps.sub": return "0 = limite padr\u00E3o do Roblox \u00B7 Max = sem limite";
                case "home.fps.max_tip": return "Sem limite (999999)";
                case "home.fps.apply": return "Aplicar FPS";
                case "home.update.title": return "Nova atualiza\u00E7\u00E3o dispon\u00EDvel";
                case "home.update.sub": return "BRstrap v{0} est\u00E1 dispon\u00EDvel no GitHub. Clique em Atualizar para instalar.";
                case "home.update.action": return "Atualizar";
                case "home.update.close": return "Fechar";
                case "home.roblox_update.title": return "Atualiza\u00E7\u00E3o do Roblox dispon\u00EDvel";
                case "home.roblox_update.action": return "Atualizar";
                case "home.roblox_update.sub": return "Seu cliente ({0}) est\u00E1 desatualizado. A vers\u00E3o mais recente \u00E9 {1}. {2}";
                case "home.roblox_update.cache_recreate": return "Ap\u00F3s atualizar, o cache de offsets ser\u00E1 recriado para o novo build (compat\u00EDvel com a vers\u00E3o dos offsets).";
                case "home.roblox_update.cache_recreate_compat": return "Ap\u00F3s atualizar, o cache de offsets ser\u00E1 recriado para o novo build para manter compatibilidade.";
                case "home.roblox_update.cta": return "A atualiza\u00E7\u00E3o autom\u00E1tica est\u00E1 desativada; clique em Atualizar para baixar e instalar a vers\u00E3o mais recente.";
                case "home.console.title": return "CONSOLE";
                case "home.console.sub": return "eventos recentes";
                case "home.console.open_logs": return "Abrir logs";
                case "home.console.clear": return "Limpar";
                case "home.console.empty": return "sem eventos ainda";
                case "home.system.title": return "SISTEMA";
                case "home.system.targets": return "alvos";
                case "home.system.catalog": return "cat\u00E1logo";
                case "home.system.version": return "vers\u00E3o";

                case "settings.title": return "CONFIGURA\u00C7\u00D5ES";
                case "settings.subtitle": return "vers\u00F5es do Roblox, aplica\u00E7\u00E3o, caminhos, backups e cat\u00E1logo";
                case "settings.language": return "IDIOMA";
                case "settings.language.sub": return "escolha o idioma do BRstrap";

                case "common.checking": return "verificando";
                case "common.ready": return "pronto";
                default: return key;
            }
        }

        private static string EnglishValue(string key)
        {
            switch (key)
            {
                case "nav.home": return "Home";
                case "nav.flags": return "FastFlags";
                case "nav.presets": return "Presets";
                case "nav.customization": return "Customization";
                case "nav.logs": return "Logs";
                case "nav.assistant": return "AI";
                case "nav.update": return "Update";
                case "nav.support": return "Support";
                case "nav.settings": return "Settings";
                case "nav.group.overview": return "OVERVIEW";
                case "nav.group.configure": return "CONFIGURE";
                case "nav.group.tools": return "TOOLS";
                case "nav.group.help": return "HELP";
                case "nav.group.system": return "SYSTEM";

                case "home.subtitle": return "FastFlags and performance \u2014 control center";
                case "home.open_roblox": return "Open Roblox";
                case "home.language.title": return "Language";
                case "home.language.subtitle": return "Choose the interface language";
                case "home.language.pt": return "Portuguese";
                case "home.language.en": return "English";
                case "home.language.es": return "Spanish";
                case "home.language.changed": return "Language changed to {0}.";
                case "home.status.checking": return "checking";
                case "home.cards.loaded_flags": return "loaded flags";
                case "home.cards.current_set": return "in current set";
                case "home.cards.roblox": return "roblox";
                case "home.cards.offsets": return "offsets";
                case "home.cards.applied": return "applied";
                case "home.cards.never": return "no applies yet";
                case "home.cards.no_client": return "No client";
                case "home.cards.roblox_not_installed": return "Roblox not installed";
                case "home.cards.roblox_running": return "Roblox running";
                case "home.cards.roblox_closed": return "Roblox closed";
                case "home.cards.catalog_external": return "external file";
                case "home.cards.catalog_embedded": return "embedded catalog";
                case "home.cards.in_memory": return "{0} in memory";
                case "home.quick.title": return "QUICK ACCESS";
                case "home.quick.hint": return "everything in one place";
                case "home.quick.flags": return "FastFlags";
                case "home.quick.flags.sub": return "editor, table and import";
                case "home.quick.presets": return "Presets";
                case "home.quick.presets.sub": return "saved sets on disk";
                case "home.quick.logs": return "Logs";
                case "home.quick.logs.sub": return "live events and history";
                case "home.quick.settings": return "Settings";
                case "home.quick.settings.sub": return "versions, paths and backups";
                case "home.actions.reapply": return "Reapply";
                case "home.actions.open_roblox_folder": return "Open Roblox folder";
                case "home.actions.copy_diagnostic": return "Copy diagnostic";
                case "home.actions.apply_flags": return "Apply flags";
                case "home.actions.open_flags_editor": return "Flags editor";
                case "home.auto_reapply.title": return "AUTO-REAPPLY";
                case "home.auto_reapply.sub": return "reapplies while Roblox is open";
                case "home.auto.on_interval": return "On, every {0}s";
                case "home.auto.off": return "Off";
                case "home.auto.on_log": return "auto-reapply on";
                case "home.auto.off_log": return "auto-reapply off";
                case "home.auto_launch.sub": return "apply flags when Roblox opens";
                case "home.auto_launch.on_log": return "apply on launch on";
                case "home.auto_launch.off_log": return "apply on launch off";
                case "home.cap.invalid": return "invalid framerate cap: 0 to disable, or 15 or higher";
                case "home.cap.disabled_log": return "framerate cap disabled: GlobalBasicSettings restored";
                case "home.cap.set_log": return "framerate cap set to {0}";
                case "home.cap.set_no_clamp": return " (no 240 clamp: FPS flags + GlobalBasicSettings)";
                case "home.cap.restart_suffix": return " \u2014 restart Roblox to apply the new cap";
                case "home.cap.restart_suffix_short": return " \u2014 restart Roblox";
                case "home.fps.title": return "FRAMERATE CAP (FPS)";
                case "home.fps.sub": return "0 = default Roblox limit \u00B7 Max = uncapped";
                case "home.fps.max_tip": return "Uncapped (999999)";
                case "home.fps.apply": return "Apply FPS";
                case "home.update.title": return "New update available";
                case "home.update.sub": return "BRstrap v{0} is available on GitHub. Click Update to install.";
                case "home.update.action": return "Update";
                case "home.update.close": return "Close";
                case "home.roblox_update.title": return "Roblox update available";
                case "home.roblox_update.action": return "Update";
                case "home.roblox_update.sub": return "Your client ({0}) is outdated. The latest version is {1}. {2}";
                case "home.roblox_update.cache_recreate": return "After updating, the offsets cache will be recreated for the new build (compatible with the offsets version).";
                case "home.roblox_update.cache_recreate_compat": return "After updating, the offsets cache will be recreated for the new build to keep compatibility.";
                case "home.roblox_update.cta": return "Automatic updates are disabled; click Update to download and install the latest version.";
                case "home.console.title": return "CONSOLE";
                case "home.console.sub": return "recent events";
                case "home.console.open_logs": return "Open logs";
                case "home.console.clear": return "Clear";
                case "home.console.empty": return "no events yet";
                case "home.system.title": return "SYSTEM";
                case "home.system.targets": return "targets";
                case "home.system.catalog": return "catalog";
                case "home.system.version": return "version";

                case "settings.title": return "SETTINGS";
                case "settings.subtitle": return "Roblox versions, apply, paths, backups and catalog";
                case "settings.language": return "LANGUAGE";
                case "settings.language.sub": return "choose the BRstrap language";

                case "common.checking": return "checking";
                case "common.ready": return "ready";
                default: return PortugueseValue(key);
            }
        }

        private static string SpanishValue(string key)
        {
            switch (key)
            {
                case "nav.home": return "Inicio";
                case "nav.flags": return "FastFlags";
                case "nav.presets": return "Presets";
                case "nav.customization": return "Personalizaci\u00F3n";
                case "nav.logs": return "Logs";
                case "nav.assistant": return "IA";
                case "nav.update": return "Actualizar";
                case "nav.support": return "Soporte";
                case "nav.settings": return "Configuraci\u00F3n";
                case "nav.group.overview": return "VISTA GENERAL";
                case "nav.group.configure": return "CONFIGURAR";
                case "nav.group.tools": return "HERRAMIENTAS";
                case "nav.group.help": return "AYUDA";
                case "nav.group.system": return "SISTEMA";

                case "home.subtitle": return "FastFlags y rendimiento \u2014 centro de control";
                case "home.open_roblox": return "Abrir Roblox";
                case "home.language.title": return "Idioma";
                case "home.language.subtitle": return "Elige el idioma de la interfaz";
                case "home.language.pt": return "Portugu\u00E9s";
                case "home.language.en": return "Ingl\u00E9s";
                case "home.language.es": return "Espa\u00F1ol";
                case "home.language.changed": return "Idioma cambiado a {0}.";
                case "home.status.checking": return "comprobando";
                case "home.cards.loaded_flags": return "flags cargadas";
                case "home.cards.current_set": return "en el conjunto actual";
                case "home.cards.roblox": return "roblox";
                case "home.cards.offsets": return "offsets";
                case "home.cards.applied": return "aplicadas";
                case "home.cards.never": return "ninguna aplicaci\u00F3n a\u00FAn";
                case "home.cards.no_client": return "Sin cliente";
                case "home.cards.roblox_not_installed": return "Roblox no instalado";
                case "home.cards.roblox_running": return "Roblox en ejecuci\u00F3n";
                case "home.cards.roblox_closed": return "Roblox cerrado";
                case "home.cards.catalog_external": return "archivo externo";
                case "home.cards.catalog_embedded": return "cat\u00E1logo integrado";
                case "home.cards.in_memory": return "{0} en memoria";
                case "home.quick.title": return "ACCESO R\u00C1PIDO";
                case "home.quick.hint": return "todo en un solo lugar";
                case "home.quick.flags": return "FastFlags";
                case "home.quick.flags.sub": return "editor, tabla e importaci\u00F3n";
                case "home.quick.presets": return "Presets";
                case "home.quick.presets.sub": return "conjuntos guardados en disco";
                case "home.quick.logs": return "Logs";
                case "home.quick.logs.sub": return "eventos e historial en vivo";
                case "home.quick.settings": return "Configuraci\u00F3n";
                case "home.quick.settings.sub": return "versiones, rutas y copias";
                case "home.actions.reapply": return "Reaplicar";
                case "home.actions.open_roblox_folder": return "Abrir carpeta de Roblox";
                case "home.actions.copy_diagnostic": return "Copiar diagn\u00F3stico";
                case "home.actions.apply_flags": return "Aplicar flags";
                case "home.actions.open_flags_editor": return "Editor de flags";
                case "home.auto_reapply.title": return "AUTO-REAPPLY";
                case "home.auto_reapply.sub": return "reaplica mientras Roblox est\u00E9 abierto";
                case "home.auto.on_interval": return "Encendido, cada {0} s";
                case "home.auto.off": return "Apagado";
                case "home.auto.on_log": return "auto-reapply encendido";
                case "home.auto.off_log": return "auto-reapply apagado";
                case "home.auto_launch.sub": return "aplica las flags al abrir Roblox";
                case "home.auto_launch.on_log": return "aplicar al abrir encendido";
                case "home.auto_launch.off_log": return "aplicar al abrir apagado";
                case "home.cap.invalid": return "l\u00EDmite de FPS inv\u00E1lido: 0 para desactivar, o 15 o m\u00E1s";
                case "home.cap.disabled_log": return "l\u00EDmite de FPS desactivado: GlobalBasicSettings restaurado";
                case "home.cap.set_log": return "l\u00EDmite de FPS definido en {0}";
                case "home.cap.set_no_clamp": return " (sin l\u00EDmite de 240: flags de FPS + GlobalBasicSettings)";
                case "home.cap.restart_suffix": return " \u2014 reinicia Roblox para aplicar el nuevo l\u00EDmite";
                case "home.cap.restart_suffix_short": return " \u2014 reinicia Roblox";
                case "home.fps.title": return "L\u00CDMITE DE FPS";
                case "home.fps.sub": return "0 = l\u00EDmite predeterminado de Roblox \u00B7 Max = sin l\u00EDmite";
                case "home.fps.max_tip": return "Sin l\u00EDmite (999999)";
                case "home.fps.apply": return "Aplicar FPS";
                case "home.update.title": return "Nueva actualizaci\u00F3n disponible";
                case "home.update.sub": return "BRstrap v{0} est\u00E1 disponible en GitHub. Haz clic en Actualizar para instalar.";
                case "home.update.action": return "Actualizar";
                case "home.update.close": return "Cerrar";
                case "home.roblox_update.title": return "Actualizaci\u00F3n de Roblox disponible";
                case "home.roblox_update.action": return "Actualizar";
                case "home.roblox_update.sub": return "Tu cliente ({0}) est\u00E1 desactualizado. La versi\u00F3n m\u00E1s reciente es {1}. {2}";
                case "home.roblox_update.cache_recreate": return "Despu\u00E9s de actualizar, la cach\u00E9 de offsets se recrear\u00E1 para la nueva build (compatible con la versi\u00F3n de offsets).";
                case "home.roblox_update.cache_recreate_compat": return "Despu\u00E9s de actualizar, la cach\u00E9 de offsets se recrear\u00E1 para la nueva build para mantener compatibilidad.";
                case "home.roblox_update.cta": return "La actualizaci\u00F3n autom\u00E1tica est\u00E1 desactivada; haz clic en Actualizar para descargar e instalar la versi\u00F3n m\u00E1s reciente.";
                case "home.console.title": return "CONSOLA";
                case "home.console.sub": return "eventos recientes";
                case "home.console.open_logs": return "Abrir logs";
                case "home.console.clear": return "Limpiar";
                case "home.console.empty": return "sin eventos a\u00FAn";
                case "home.system.title": return "SISTEMA";
                case "home.system.targets": return "destinos";
                case "home.system.catalog": return "cat\u00E1logo";
                case "home.system.version": return "versi\u00F3n";

                case "settings.title": return "CONFIGURACI\u00D3N";
                case "settings.subtitle": return "versiones de Roblox, aplicaci\u00F3n, rutas, copias y cat\u00E1logo";
                case "settings.language": return "IDIOMA";
                case "settings.language.sub": return "elige el idioma de BRstrap";

                case "common.checking": return "comprobando";
                case "common.ready": return "listo";
                default: return PortugueseValue(key);
            }
        }
    }
}
