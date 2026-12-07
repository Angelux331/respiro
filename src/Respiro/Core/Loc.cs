using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;

namespace Respiro.Core;

/// <summary>
/// Spanish/English strings. XAML binds with {Binding [key], Source={x:Static core:Loc.I}},
/// so switching language updates every open window at once.
/// </summary>
public sealed class Loc : INotifyPropertyChanged
{
    public static Loc I { get; } = new();
    public event PropertyChangedEventHandler? PropertyChanged;

    public bool Spanish { get; private set; } = true;
    public CultureInfo Culture { get; private set; } = new("es-ES");

    public void Apply(LangChoice choice)
    {
        bool es = choice switch
        {
            LangChoice.Es => true,
            LangChoice.En => false,
            _ => CultureInfo.CurrentUICulture.TwoLetterISOLanguageName != "en" &&
                 (CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "es" ||
                  CultureInfo.InstalledUICulture.TwoLetterISOLanguageName == "es"),
        };
        Spanish = es;
        Culture = es ? new CultureInfo("es-ES") : new CultureInfo("en-US");
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs("Item[]"));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Spanish)));
        Changed?.Invoke();
    }

    public event Action? Changed;

    public string this[string key]
    {
        get
        {
            if (Strings.TryGetValue(key, out var pair)) return Spanish ? pair.Es : pair.En;
            return key;
        }
    }

    public string F(string key, params object[] args) => string.Format(Culture, this[key], args);

    private static readonly string[] PhrasesEs =
    {
        "Vuelve a donde empezaste",
        "Recuerda por qué empezaste",
        "Lo que quiero ahora no es lo que más quiero",
        "Cinco minutos más nunca son cinco minutos",
        "Mi tiempo vale más que este clic",
    };

    private static readonly string[] PhrasesEn =
    {
        "Go back to where you started",
        "Remember why you started",
        "What I want now is not what I want most",
        "Five more minutes is never five minutes",
        "My time is worth more than this click",
    };

    /// <summary>A sentence to type before removing a block (from Umbral).</summary>
    public string RandomPhrase()
    {
        var list = Spanish ? PhrasesEs : PhrasesEn;
        return list[Random.Shared.Next(list.Length)];
    }

    private static readonly Dictionary<string, (string Es, string En)> Strings = new()
    {
        ["app.tagline"] = ("Pausas para la vista, el cuerpo y el agua", "Breaks for your eyes, body and water"),

        ["nav.today"] = ("Hoy", "Today"),
        ["nav.reminders"] = ("Recordatorios", "Reminders"),
        ["nav.settings"] = ("Ajustes", "Settings"),

        ["rem.Eyes"] = ("Vista", "Eyes"),
        ["rem.Stretch"] = ("Estirarse", "Stretch"),
        ["rem.Water"] = ("Agua", "Water"),
        ["rem.Posture"] = ("Postura", "Posture"),
        ["rem.Eyes.desc"] = ("Regla 20-20-20: cada 20 minutos, mira algo a 6 metros durante 20 segundos.",
                             "The 20-20-20 rule: every 20 minutes, look at something 20 feet away for 20 seconds."),
        ["rem.Stretch.desc"] = ("Levántate, estira la espalda y las piernas y camina un poco.",
                                "Stand up, stretch your back and legs, and walk a little."),
        ["rem.Water.desc"] = ("Un aviso para beber un vaso de agua. Lo marcas como hecho con un clic.",
                              "A nudge to drink a glass of water. One click marks it done."),
        ["rem.Posture.desc"] = ("Espalda apoyada, hombros sueltos y la pantalla a la altura de los ojos.",
                                "Back supported, shoulders loose, screen at eye level."),

        ["today.lanes"] = ("Próximos descansos", "Coming up"),
        ["today.lanes.hint"] = ("Solo cuenta mientras estás frente a la pantalla.", "Only counts while you're at the screen."),
        ["today.now"] = ("Ahora", "Now"),
        ["today.off"] = ("Desactivado", "Off"),
        ["today.waiting"] = ("En espera", "Waiting"),
        ["today.take"] = ("Hacerlo ya", "Take it now"),
        ["today.noneOn"] = ("No tienes ningún recordatorio activo.", "You have no reminders turned on."),
        ["today.noneOn.action"] = ("Elegir recordatorios", "Choose reminders"),

        ["status.running"] = ("Activo", "Running"),
        ["status.paused"] = ("En pausa hasta las {0}", "Paused until {0}"),
        ["status.pausedIndef"] = ("En pausa", "Paused"),
        ["status.quiet"] = ("Horario silencioso hasta las {0}", "Quiet hours until {0}"),
        ["status.fullscreen"] = ("Esperando: hay una app a pantalla completa", "Waiting: a full-screen app is open"),
        ["status.away"] = ("Estás fuera: cuenta como descanso", "You're away: it counts as a break"),
        ["status.resume"] = ("Reanudar", "Resume"),
        ["status.pause"] = ("Pausar", "Pause"),

        ["focus.title"] = ("Enfoque", "Focus"),
        ["focus.block"] = ("Bloque {0} de {1}", "Block {0} of {1}"),
        ["focus.start"] = ("Empezar bloque", "Start block"),
        ["focus.pause"] = ("Pausar", "Pause"),
        ["focus.resume"] = ("Continuar", "Resume"),
        ["focus.stop"] = ("Terminar", "Stop"),
        ["focus.ready"] = ("Listo para empezar", "Ready when you are"),
        ["focus.running"] = ("Concentrado", "In focus"),
        ["focus.paused"] = ("En pausa", "Paused"),
        ["focus.onBreak"] = ("Descanso", "Break"),
        ["focus.endsAt"] = ("Termina a las {0}", "Ends at {0}"),
        ["focus.plan"] = ("{0} min de enfoque · {1} min de descanso", "{0} min focus · {1} min break"),

        ["day.title"] = ("Tu día", "Your day"),
        ["day.active"] = ("Frente a la pantalla", "At the screen"),
        ["day.focus"] = ("Enfocado", "Focused"),
        ["day.breaks"] = ("Descansos hechos", "Breaks taken"),
        ["day.skipped"] = ("{0} saltados", "{0} skipped"),
        ["day.skipped1"] = ("1 saltado", "1 skipped"),
        ["day.noneSkipped"] = ("Ninguno saltado", "None skipped"),
        ["day.water"] = ("Vasos de agua", "Glasses of water"),
        ["day.blocks"] = ("{0} bloques", "{0} blocks"),
        ["day.blocks1"] = ("1 bloque", "1 block"),
        ["week.title"] = ("Últimos 7 días", "Last 7 days"),
        ["week.legend"] = ("Minutos de enfoque por día", "Focus minutes per day"),
        ["week.empty"] = ("Aún no hay historial. Aparecerá aquí a medida que uses Respiro.",
                          "No history yet. It fills in as you use Respiro."),

        ["rp.title"] = ("Recordatorios", "Reminders"),
        ["rp.sub"] = ("Respiro solo cuenta el tiempo que pasas frente al ordenador.", "Respiro only counts the time you spend at the computer."),
        ["rp.every"] = ("Cada", "Every"),
        ["rp.length"] = ("Duración", "Length"),
        ["rp.style"] = ("Aviso", "Style"),
        ["rp.style.Card"] = ("Tarjeta", "Card"),
        ["rp.style.FullScreen"] = ("Pantalla completa", "Full screen"),
        ["rp.nudge"] = ("Aviso con botón «Hecho»", "Nudge with a Done button"),
        ["rp.focus"] = ("Bloques de enfoque", "Focus blocks"),
        ["rp.focus.sub"] = ("Empiezas cada bloque desde Hoy o desde la bandeja.", "Start each block from Today or from the tray."),
        ["rp.focusLen"] = ("Enfoque", "Focus"),
        ["rp.short"] = ("Descanso corto", "Short break"),
        ["rp.long"] = ("Descanso largo", "Long break"),
        ["rp.longEvery"] = ("Descanso largo cada", "Long break every"),

        ["unit.min"] = ("min", "min"),
        ["unit.sec"] = ("s", "s"),
        ["unit.blocks"] = ("bloques", "blocks"),
        ["unit.h"] = ("h", "h"),

        ["set.title"] = ("Ajustes", "Settings"),
        ["set.appearance"] = ("Apariencia", "Appearance"),
        ["set.theme"] = ("Tema", "Theme"),
        ["theme.System"] = ("Sistema", "System"),
        ["theme.Light"] = ("Claro", "Light"),
        ["theme.Dark"] = ("Oscuro", "Dark"),
        ["set.accent"] = ("Color", "Colour"),
        ["set.accent.d"] = ("El color de la luz: carriles, anillo de enfoque, interruptores, descansos e icono de la bandeja.",
                            "The colour of the light: lanes, focus ring, switches, breaks and the tray icon."),
        ["accent.Boreal"] = ("Boreal", "Boreal"),
        ["accent.System"] = ("De Windows", "Windows"),
        ["accent.Custom"] = ("Personalizado", "Custom"),
        ["set.accent.system"] = ("Usa el color de énfasis de Windows (Configuración → Personalización → Colores) y cambia cuando lo cambias allí.",
                                 "Uses the Windows accent colour (Settings → Personalization → Colors) and follows it when you change it there."),
        ["set.accent.none"] = ("No se pudo leer el color de Windows: se usa Boreal.", "Couldn't read the Windows colour: Boreal is used."),
        ["set.accent.hex"] = ("Código", "Code"),
        ["set.accent.bad"] = ("Escribe un color como #38C8FF.", "Type a colour like #38C8FF."),
        ["set.lang"] = ("Idioma", "Language"),
        ["lang.System"] = ("Sistema", "System"),
        ["lang.Es"] = ("Español", "Español"),
        ["lang.En"] = ("English", "English"),
        ["set.behaviour"] = ("Cuándo avisar", "When to remind"),
        ["set.autostart"] = ("Iniciar con Windows", "Start with Windows"),
        ["set.autostart.d"] = ("Respiro se abre en la bandeja al iniciar sesión, con permisos de administrador y sin el aviso de UAC.", "Respiro opens in the tray when you sign in, with administrator rights and no UAC prompt."),
        ["set.idle"] = ("Contar la ausencia como descanso", "Count time away as a break"),
        ["set.idle.d"] = ("Si no usas el ratón ni el teclado durante este tiempo, los contadores vuelven a empezar.",
                          "If you don't touch the mouse or keyboard for this long, the counters start over."),
        ["set.fullscreen"] = ("No interrumpir apps a pantalla completa", "Don't interrupt full-screen apps"),
        ["set.fullscreen.d"] = ("Presentaciones, videollamadas, juegos y vídeos. Los avisos esperan a que salgas.",
                                "Presentations, calls, games and videos. Reminders wait until you're done."),
        ["set.quiet"] = ("Horario silencioso", "Quiet hours"),
        ["set.quiet.d"] = ("Sin avisos entre estas horas.", "No reminders between these times."),
        ["set.from"] = ("Desde", "From"),
        ["set.to"] = ("Hasta", "To"),
        ["set.sound"] = ("Sonido suave al avisar", "Soft chime with reminders"),
        ["set.sound.d"] = ("Un tono breve y bajo, sin sobresaltos.", "A short, low tone. No jump scares."),
        ["set.strict"] = ("Modo estricto", "Strict mode"),
        ["set.strict.d"] = ("Quita «Saltar» y «Posponer» de los descansos a pantalla completa.",
                            "Removes Skip and Snooze from full-screen breaks."),
        ["set.data"] = ("Tus datos", "Your data"),
        ["set.data.d"] = ("Ajustes e historial se guardan solo en este equipo.", "Settings and history stay on this PC."),
        ["set.openData"] = ("Abrir carpeta", "Open folder"),
        ["set.version"] = ("Respiro {0}", "Respiro {0}"),

        ["brk.Eyes.title"] = ("Mira lejos", "Look far away"),
        ["brk.Eyes.body"] = ("Busca algo a unos 6 metros (una ventana, el fondo de la sala) y deja que la vista se relaje.",
                             "Find something about 20 feet away, a window or the far wall, and let your eyes relax."),
        ["brk.Stretch.title"] = ("Levántate un momento", "Stand up for a moment"),
        ["brk.Stretch.body"] = ("Estira los brazos hacia arriba, gira el cuello despacio y da unos pasos.",
                                "Reach your arms up, roll your neck slowly and take a few steps."),
        ["brk.Focus.title"] = ("Bloque terminado", "Block done"),
        ["brk.Focus.body"] = ("Aléjate de la pantalla. Cuando vuelvas, empieza el siguiente bloque desde Hoy o desde la bandeja.",
                              "Step away from the screen. When you're back, start the next block from Today or the tray."),
        ["brk.LongFocus.title"] = ("Descanso largo", "Long break"),
        ["brk.LongFocus.body"] = ("Has encadenado {0} bloques. Sal a por agua, camina, mira por la ventana.",
                                  "That's {0} blocks in a row. Get some water, walk, look out the window."),
        ["brk.in"] = ("Inspira", "Breathe in"),
        ["brk.out"] = ("Suelta", "Breathe out"),
        ["brk.done"] = ("Listo. Buen trabajo.", "Done. Nice work."),
        ["brk.skip"] = ("Saltar", "Skip"),
        ["brk.snooze"] = ("Posponer 5 min", "Snooze 5 min"),
        ["brk.strictNote"] = ("Modo estricto activado", "Strict mode is on"),
        ["brk.esc"] = ("Esc para saltar", "Esc to skip"),

        ["nudge.Water.title"] = ("Bebe agua", "Drink some water"),
        ["nudge.Water.body"] = ("Un vaso ahora. Han pasado {0} desde el último aviso.", "A glass now. It's been {0} since the last reminder."),
        ["nudge.Posture.title"] = ("Revisa tu postura", "Check your posture"),
        ["nudge.Posture.body"] = ("Espalda apoyada, hombros abajo y sueltos, pantalla a la altura de los ojos.",
                                  "Back supported, shoulders down and loose, screen at eye level."),
        ["nudge.done"] = ("Hecho", "Done"),
        ["nudge.later"] = ("En 10 min", "In 10 min"),
        ["nudge.start"] = ("Empezar", "Start"),

        ["fly.next"] = ("Siguiente descanso", "Next break"),
        ["fly.in"] = ("{0} en {1}", "{0} in {1}"),
        ["fly.pauseFor"] = ("Pausar", "Pause"),
        ["fly.p30"] = ("30 min", "30 min"),
        ["fly.p60"] = ("1 h", "1 h"),
        ["fly.pInf"] = ("Hasta reanudar", "Until I resume"),
        ["fly.open"] = ("Abrir Respiro", "Open Respiro"),
        ["fly.quit"] = ("Salir", "Quit"),
        ["fly.allOff"] = ("Todos los recordatorios están apagados", "All reminders are off"),

        ["tray.tip"] = ("Respiro · {0} en {1}", "Respiro · {0} in {1}"),
        ["tray.tipPaused"] = ("Respiro · en pausa", "Respiro · paused"),
        ["tray.tipOff"] = ("Respiro", "Respiro"),
        ["menu.open"] = ("Abrir Respiro", "Open Respiro"),
        ["menu.pause30"] = ("Pausar 30 minutos", "Pause for 30 minutes"),
        ["menu.pause60"] = ("Pausar 1 hora", "Pause for 1 hour"),
        ["menu.resume"] = ("Reanudar", "Resume"),
        ["menu.quit"] = ("Salir", "Quit"),
        // ----- website blocking (from Umbral) -----
        ["nav.block"] = ("Bloqueo", "Blocking"),
        ["blk.title"] = ("Bloqueo de webs", "Website blocking"),
        ["blk.sub"] = ("Bloquea tu lista en todos los navegadores a la vez. Para quitar un bloqueo hay que escribir una frase.",
                       "Blocks your list in every browser at once. Removing a block means typing a sentence."),
        ["blk.on"] = ("Bloqueo activado", "Blocking on"),
        ["blk.off"] = ("Bloqueo desactivado", "Blocking off"),
        ["blk.onSub"] = ("{0} sitios bloqueados en todos los navegadores", "{0} sites blocked in every browser"),
        ["blk.offSub"] = ("Activa el interruptor para bloquear tu lista", "Turn the switch on to block your list"),
        ["blk.stateOn"] = ("Activado", "On"),
        ["blk.stateOff"] = ("Desactivado", "Off"),
        ["blk.statSites"] = ("sitios en la lista", "sites on the list"),
        ["blk.statSince"] = ("protegido desde", "protected since"),
        ["blk.statSinceNone"] = ("sin protección ahora", "not protected now"),
        ["blk.statBoot"] = ("inicio con Windows", "start with Windows"),
        ["blk.hint"] = ("Funciona en Chrome, Edge, Firefox, Brave, Opera y cualquier otro navegador.", "Works in Chrome, Edge, Firefox, Brave, Opera and any other browser."),
        ["blk.more"] = ("+{0} más", "+{0} more"),
        ["blk.editList"] = ("Editar lista", "Edit list"),
        ["blk.addPh"] = ("Añade una web o una página, p. ej. ejemplo.com o instagram.com/reels", "Add a site or a page, e.g. example.com or instagram.com/reels"),
        ["blk.add"] = ("Añadir", "Add"),
        ["blk.search"] = ("Buscar en tu lista por nombre o dirección", "Search your list by name or address"),
        ["blk.clear"] = ("Borrar búsqueda", "Clear search"),
        ["blk.noMatch"] = ("Ningún sitio coincide con «{0}».", "No site matches \"{0}\"."),
        ["blk.countOf"] = ("{0} de {1}", "{0} of {1}"),
        ["blk.expand"] = ("Mostrar sección", "Show section"),
        ["blk.collapse"] = ("Ocultar sección", "Hide section"),
        ["blk.invalid"] = ("Ese dominio no parece válido.", "That doesn't look like a valid domain."),
        ["blk.exists"] = ("Ese dominio ya está en la lista.", "That domain is already on the list."),
        ["blk.custom"] = ("Tus dominios", "Your domains"),
        ["blk.customEmpty"] = ("Aún no has añadido ningún dominio. Escríbelo arriba y pulsa Intro.", "You haven't added any domains yet. Type one above and press Enter."),
        ["blk.paths"] = ("Páginas concretas", "Specific pages"),
        ["blk.pathsEmpty"] = ("Escribe arriba una página, p. ej. instagram.com/reels, para bloquear solo esa parte de la web.", "Type a page above, e.g. instagram.com/reels, to block only that part of the site."),
        ["blk.defaults"] = ("Predeterminados", "Defaults"),
        ["blk.defaultsEmpty"] = ("Has quitado todos los predeterminados.", "You've removed every default."),
        ["blk.restore"] = ("Restaurar predeterminados ({0})", "Restore defaults ({0})"),
        ["blk.remove"] = ("Quitar", "Remove"),
        ["blk.edit"] = ("Editar", "Edit"),
        ["blk.namePh"] = ("Nombre (opcional)", "Name (optional)"),
        ["blk.domainPh"] = ("dominio.com", "domain.com"),
        ["blk.save"] = ("Guardar", "Save"),
        ["blk.cancel"] = ("Cancelar", "Cancel"),
        ["blk.umbral"] = ("Umbral también está instalado y arranca con Windows. Quita su inicio automático, o desinstálalo, para que no se pisen: Respiro ya hace el bloqueo.",
                          "Umbral is also installed and starts with Windows. Turn off its autostart, or uninstall it, so the two don't clash: Respiro now does the blocking."),
        ["ext.activeIn"] = ("Extensión activa en {0}.", "Extension active in {0}."),
        ["ext.missing"] = ("Falta la extensión del navegador: sin ella estas páginas no se bloquean.", "The browser extension is missing: without it these pages aren't blocked."),
        ["ext.missingIdle"] = ("Para bloquear páginas concretas hace falta la extensión en tu navegador.", "Blocking specific pages needs the extension in your browser."),
        ["ext.noBrowser"] = ("No se encontró Chrome, Edge, Brave, Opera, Opera GX ni Vivaldi. Firefox no admite esta extensión.", "Chrome, Edge, Brave, Opera, Opera GX or Vivaldi weren't found. Firefox doesn't support this extension."),
        ["ext.howTo"] = ("Cómo instalarla", "How to install it"),
        ["ext.other"] = ("Instalar en otro navegador", "Install in another browser"),
        ["ext.hide"] = ("Ocultar guía", "Hide guide"),
        ["ext.step1"] = ("1. En Chrome, Edge, Brave, Opera, Opera GX o Vivaldi, pega esta dirección en la barra y pulsa Intro:", "1. In Chrome, Edge, Brave, Opera, Opera GX or Vivaldi, paste this address in the address bar and press Enter:"),
        ["ext.step2"] = ("2. Activa el «Modo de desarrollador» (en Chrome, arriba a la derecha; en Edge, en el menú de la izquierda).", "2. Turn on \"Developer mode\" (top right in Chrome; in the left menu in Edge)."),
        ["ext.step3"] = ("3. Pulsa «Cargar descomprimida» (en Edge, «Cargar desempaquetada») y elige esta carpeta:", "3. Click \"Load unpacked\" and choose this folder:"),
        ["ext.notes"] = ("Para que funcione también en incógnito, activa «Permitir en incógnito» en los detalles de la extensión. Si actualizas Respiro, pulsa «Recargar» en la extensión. Firefox no admite extensiones sin firmar: allí solo se bloquean las webs completas.",
                         "To make it work in incognito too, turn on \"Allow in Incognito\" in the extension's details. After updating Respiro, click \"Reload\" on the extension. Firefox doesn't allow unsigned extensions: there only whole sites are blocked."),
        ["ext.copy"] = ("Copiar", "Copy"),
        ["ext.copied"] = ("Copiado", "Copied"),
        ["ext.openFolder"] = ("Abrir carpeta", "Open folder"),
        ["red.title"] = ("Redirección (opcional)", "Redirect (optional)"),
        ["red.ph"] = ("https://a-donde-quieres-ir.com", "https://where-you-want-to-go.com"),
        ["red.save"] = ("Guardar", "Save"),
        ["red.remove"] = ("Quitar redirección", "Remove redirect"),
        ["red.invalid"] = ("Escribe una dirección web válida que no esté en tu lista de bloqueo.", "Enter a valid web address that isn't on your block list."),
        ["red.help"] = ("En vez de quedarse sin conexión, cualquier sitio bloqueado llevará a esta página en la misma pestaña. Para eso Respiro instala un certificado local que solo vale para los sitios de tu lista; se borra al quitar la redirección. En Firefox puede hacer falta activar security.enterprise_roots.enabled.",
                        "Instead of failing to load, any blocked site goes to this page in the same tab. For that, Respiro installs a local certificate that only works for the sites on your list; it's removed when you remove the redirect. Firefox may need security.enterprise_roots.enabled turned on."),
        ["red.portBusy"] = ("Otro programa está usando el puerto 443, así que la redirección no puede funcionar. Los sitios siguen bloqueados.", "Another program is using port 443, so redirects can't work. The sites stay blocked."),
        ["red.stateOn"] = ("Los sitios bloqueados llevan a {0}", "Blocked sites go to {0}"),
        ["red.stateOff"] = ("Sin redirección: los sitios bloqueados no cargan.", "No redirect: blocked sites don't load."),
        ["err.redirect"] = ("No se pudo preparar la redirección. Los sitios siguen bloqueados.", "Couldn't set up the redirect. The sites stay blocked."),
        ["err.hosts"] = ("No se pudo modificar el archivo hosts. Puede que el antivirus lo esté protegiendo.", "Couldn't change the hosts file. Your antivirus may be protecting it."),
        ["confirm.title"] = ("Antes de desbloquear", "Before you unblock"),
        ["confirm.body"] = ("Escribe esta frase para continuar:", "Type this sentence to continue:"),
        ["confirm.cancel"] = ("Mantener bloqueado", "Keep blocked"),
        ["confirm.ok"] = ("Desbloquear", "Unblock"),
        ["confirm.noPaste"] = ("Hay que escribirla, no pegarla.", "Type it, don't paste it."),
        ["confirm.offAll"] = ("Vas a desactivar el bloqueo completo.", "You're about to turn blocking off completely."),
        ["confirm.unblock"] = ("Vas a desbloquear {0}.", "You're about to unblock {0}."),
        ["confirm.removeSite"] = ("Vas a quitar {0} de la lista.", "You're about to remove {0} from the list."),
        ["confirm.change"] = ("Vas a dejar de bloquear {0} y bloquear {1} en su lugar.", "You're about to stop blocking {0} and block {1} instead."),
        ["set.system"] = ("Sistema", "System"),
        ["set.tray"] = ("Al cerrar, minimizar a la bandeja", "Minimize to the tray when closing"),
        ["set.tray.d"] = ("La ventana se oculta y Respiro sigue junto al reloj, con los recordatorios y el bloqueo funcionando.", "The window hides and Respiro stays next to the clock, with reminders and blocking still working."),
        ["set.blocking"] = ("Bloqueo de webs", "Website blocking"),
        ["set.blocking.about"] = ("El bloqueo usa el archivo hosts de Windows, así que sigue activo aunque cierres Respiro. Para dejar de bloquear, desactívalo en Bloqueo.",
                                  "Blocking uses the Windows hosts file, so it stays on even if you quit Respiro. To stop blocking, turn it off in Blocking."),
        ["fly.block"] = ("Bloqueo de webs", "Website blocking"),
        ["fly.blockCount"] = ("{0} sitios en la lista", "{0} sites on the list"),
        ["fly.showSites"] = ("Ver sitios", "Show sites"),
        ["fly.hideSites"] = ("Ocultar sitios", "Hide sites"),
        ["menu.blockOn"] = ("Activar bloqueo de webs", "Turn website blocking on"),
        ["menu.blockOff"] = ("Desactivar bloqueo de webs…", "Turn website blocking off…"),
        ["welcome"] = ("Respiro está en la bandeja. Haz clic en el azulejo para ver tu próximo descanso.",
                       "Respiro is in the tray. Click the tile to see your next break."),
    };
}
