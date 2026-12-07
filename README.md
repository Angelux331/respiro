# Respiro

**Pausas para la vista, el cuerpo y el agua, y bloqueo de webs que distraen.** Respiro vive en la bandeja del sistema y hace dos cosas:

- **Recordatorios.** Te avisa de que toca descansar, pero solo cuenta el tiempo que de verdad pasas frente a la pantalla.
- **Bloqueo de webs.** Bloquea tu lista de sitios en todos los navegadores a la vez. Viene de **Umbral**, que ahora forma parte de Respiro.

El diseño se llama **Boreal**: una consola grafito con luz polar, en tema claro y oscuro.

![Hoy, tema claro](docs/capturas/es-light-today.png)

## Para qué sirve

### Recordatorios

Pasar horas delante del ordenador sin apartar la vista, sin levantarse y sin beber agua se nota al final del día: ojos secos, espalda cargada y cabeza espesa. Respiro te recuerda cuatro cosas, con un mensaje concreto para cada una:

| Recordatorio | Por defecto | Qué hace |
|---|---|---|
| **Vista** | cada 20 min, 20 s | La regla 20-20-20: mirar algo a 6 metros. Sale en una tarjeta pequeña que no te quita el foco del teclado. |
| **Estirarse** | cada 50 min, 2 min | Descanso a pantalla completa con cuenta atrás. |
| **Agua** | cada 60 min | Un aviso con el botón «Hecho»; lleva la cuenta de vasos del día. |
| **Postura** | cada 30 min (apagado) | Un aviso breve para recolocarte. |

Además incluye **bloques de enfoque**: 25 min de trabajo, 5 de descanso y uno largo cada 4 bloques. Todo se puede cambiar.

- **Si te vas, cuenta como descanso.** Si pasas 5 minutos sin tocar el ratón ni el teclado, los contadores vuelven a empezar.
- **No interrumpe lo importante.** Con una presentación, una videollamada, un juego o un vídeo a pantalla completa, los avisos esperan. También puedes fijar un horario silencioso.
- **Siempre puedes saltar o posponer** un descanso, salvo que actives el *modo estricto*.

### Bloqueo de webs

Bloquea los sitios de tu lista en **todos los navegadores a la vez** (Chrome, Edge, Firefox, Brave, Opera…) con un solo interruptor.

- **Activar es inmediato.** Para quitar cualquier bloqueo hay que escribir una frase que aparece en pantalla, como «Vuelve a donde empezaste». Eso vale para apagar el interruptor, desactivar un sitio, borrarlo o cambiarle el dominio.
- **La frase no se puede pegar:** hay que escribirla. Las tildes y las mayúsculas dan igual.
- **Lista predeterminada:** YouTube, TikTok, los Reels de Instagram, Facebook, X, Reddit, Twitch, Netflix, Pinterest, 9GAG y Tumblr. Puedes desactivar o quitar cualquiera y restaurarlos después.
- **Tus propios dominios:** escribe `ejemplo.com` y pulsa Intro.
- **Páginas concretas:** escribe `instagram.com/reels` o `youtube.com/shorts` para bloquear solo esa parte de la web.
- **Cada sitio muestra su propio icono**, descargado de la web una vez y guardado en la carpeta de datos.

## Cómo abrirlo

1. Haz doble clic en **`Respiro.lnk`**, en esta carpeta, o en **`app\Respiro.exe`**.
2. **Windows pedirá permiso de administrador.** El bloqueo lo necesita para escribir en el archivo `hosts`, que es lo que hace que funcione en cualquier navegador.
3. Desde entonces vive en la **bandeja del sistema**, junto al reloj: es un pequeño cuadrado grafito con una línea de luz verde.
4. Si quieres que arranque solo, ve a **Ajustes → Iniciar con Windows**. Se crea una tarea en el Programador de tareas (`Respiro`) que lo abre en la bandeja, con permisos de administrador y sin el aviso de UAC en cada inicio.

Requisito: el **.NET 10 Desktop Runtime**, que ya está instalado en este equipo.

### Si ya usabas Umbral

- La primera vez que se abre, Respiro **importa tu lista, tu interruptor y tu redirección** desde `%AppData%\Umbral\settings.json`. Solo lee ese archivo.
- Usa la misma sección del archivo `hosts` y la misma carpeta de la extensión (`C:\ProgramData\Umbral\extension`). Así no hay que volver a instalar la extensión ni quedan bloques duplicados.
- **Quita Umbral del inicio automático** (en sus Ajustes) o desinstálalo, para que las dos apps no se pisen. Si Umbral sigue arrancando con Windows, Respiro te avisa en la pantalla Bloqueo.

## Cómo se usa

### La bandeja

- **Clic en el icono** abre el widget, que muestra:
  - el siguiente descanso y los recordatorios en miniatura;
  - el enfoque y la pausa rápida;
  - el **bloqueo de webs**, con su interruptor y la lista de sitios desplegable.
- **Doble clic** abre la ventana principal.
- **Clic derecho** abre un menú con el estilo de la app. Arriba indica el siguiente descanso y si el bloqueo está activo; debajo están abrir, pausar o reanudar, activar o desactivar el bloqueo y, aparte en rosa, salir.
- El anillo de luz del icono de la bandeja **se llena** a medida que se acerca el siguiente descanso. Se pone **rosa** cuando toca y **gris**, con el signo de pausa, cuando está en pausa.

### Pantallas

- **Hoy**
  - Cada recordatorio es un **hilo de luz con regla**: una barra continua que se llena hasta el siguiente descanso. Termina en una cabeza de luz que brilla más cuanto más cerca está, y debajo una regla marca cada 5 minutos.
  - Verde es lo normal, cian el próximo y rosa significa *ahora*. Una línea discontinua indica *apagado*, y una cabeza punteada, *pospuesto*.
  - Debajo están el anillo de enfoque, el resumen del día y los últimos 7 días.
- **Recordatorios**: enciende o apaga cada uno, con intervalo, duración y tipo de aviso. Aquí también se configuran los bloques de enfoque.
- **Bloqueo**
  - Arriba, el interruptor junto a las líneas reales que Respiro escribe en el archivo `hosts`; sus dominios se encienden en verde mientras bloquean.
  - Debajo, tres cifras: sitios en la lista, desde cuándo está activo y si arranca con Windows.
  - Luego vienen las listas: tus dominios, las páginas concretas y los predeterminados. Cada sitio se puede editar (nombre y dominio), desactivar o quitar.
  - Un **buscador** filtra las tres listas a la vez, por nombre o dirección, y cada sección indica cuántos coinciden («1 de 10»). Esc borra la búsqueda.
  - Cada sección se **oculta o se muestra** al pulsar su título, y Respiro recuerda cuáles dejaste ocultas.
- **Ajustes**: **una sola pantalla para todo**.
  - Apariencia: tema, idioma y **color**. El color puede ser Boreal (el verde de serie), **el de Windows** (sigue tu color de énfasis y cambia cuando lo cambias allí) o **uno personalizado**, elegido de una paleta o con su código (#38C8FF). Respiro deriva de ese color el resto de tonos con buen contraste en claro y oscuro, y el icono de la bandeja lo usa también.
  - Sistema: iniciar con Windows y minimizar a la bandeja al cerrar.
  - Cuándo avisar: ausencia, pantalla completa, horario silencioso, sonido y modo estricto.
  - Bloqueo de webs: la redirección opcional.
  - Tus datos.

Durante un descanso, unas cortinas de aurora **suben y bajan al ritmo de la respiración** (4 s inspirando y 4 s soltando) detrás de un panel con la cuenta atrás. Si tienes desactivadas las animaciones de Windows, se quedan quietas.

### Páginas concretas: la extensión del navegador

El archivo `hosts` solo entiende nombres de dominio, así que las páginas concretas las aplica una **extensión** que viene con Respiro. Funciona en Chrome, Edge, Brave, Opera, Opera GX y Vivaldi, y se instala una vez por navegador. La pantalla Bloqueo tiene la guía, con botones para copiar:

1. Pega `chrome://extensions` en la barra de direcciones (funciona también en Edge, Brave y Opera).
2. Activa el **Modo de desarrollador**.
3. Pulsa **Cargar descomprimida** (en Edge, «Cargar desempaquetada») y elige `C:\ProgramData\Umbral\extension`.

Cómo se comporta:

- La regla es un tramo de ruta en cualquier parte de la dirección. `/reels` cubre `/reels`, cada vídeo (`/reel/…`) y la pestaña Reels de un perfil (`/usuario/reels`), y deja libre el resto de Instagram.
- Respiro escribe las reglas en **cualquier carpeta desde la que tengas cargada la extensión**, aunque no sea la recomendada.
- Bloquea tanto al abrir la dirección como al entrar desde dentro de la web, aunque la página cambie sin recargar.
- Los cambios llegan a la extensión en la siguiente navegación, o como mucho en 30 segundos. Si cierras Respiro, conserva las últimas reglas.
- En incógnito hay que activar «Permitir en incógnito».
- Al actualizar Respiro, pulsa **Recargar** en la extensión (en `chrome://extensions` u `opera://extensions`) para que use la versión nueva.
- Solo bloquea mientras el **bloqueo de webs está activado** en Respiro.
- **Firefox no admite extensiones sin firmar:** allí solo funciona el bloqueo de webs completas.
- Es una herramienta de autocontrol: desactivar la extensión en el navegador la salta.

### Redirección opcional

En **Ajustes → Bloqueo de webs → Redirección** puedes poner una página de destino para todos los sitios bloqueados. Cualquier sitio de la lista llevará a esa dirección en la misma pestaña; sin destino, simplemente no carga.

Para que funcione con HTTPS, Respiro instala en Windows un certificado raíz propio que:

- **solo vale para los sitios de tu lista**: está limitado con *Name Constraints*, así que no sirve para ninguna otra web ni para direcciones IP;
- tiene una clave privada que no se puede exportar;
- se borra al quitar la redirección, y se rehace al cambiar la lista.

El servidor solo redirige la navegación principal; un vídeo incrustado en otra web se queda vacío. Si otro programa ocupa el puerto 443, el sitio sigue bloqueado sin más. En Firefox puede hacer falta activar `security.enterprise_roots.enabled`.

## Bueno saber

- **El bloqueo sigue activo aunque cierres Respiro**, porque queda escrito en el archivo `hosts`. Para dejar de bloquear, desactívalo desde la app.
- Respiro solo escribe entre sus marcas (`# >>> Umbral (Respiro)` … `# <<< Umbral`) y nunca toca el resto del archivo `hosts`.
- Si una web ya estaba abierta, puede seguir funcionando un minuto, hasta que el navegador olvide la dirección guardada.

## Datos

Todo se guarda solo en este equipo, en `%AppData%\Respiro\`:

- `settings.json`: tus ajustes, recordatorios y lista de bloqueo, en un solo archivo;
- `stats.json`: el historial de los últimos 60 días;
- `icons\`: los iconos de los sitios bloqueados;
- `error.log`: solo aparece si algo falla; anota el error para poder arreglarlo.

Respiro no envía tus datos a ningún sitio. Solo se conecta a internet para descargar el icono de cada web de tu lista. Como esas webs apuntan a 0.0.0.0 en tu PC, resuelve su dirección real con DNS cifrado (Cloudflare 1.1.1.1 y, si falla, Google 8.8.8.8).

**Para desinstalar:**

1. Quita la redirección, para que se borre el certificado.
2. Desactiva el bloqueo.
3. Desmarca «Iniciar con Windows».
4. Borra la carpeta.

## Opciones para usuarios avanzados

```powershell
& "app\Respiro.exe" --tray
```
Arranca directamente en la bandeja, sin abrir la ventana. Es lo que usa el inicio con Windows.

```powershell
& "app\Respiro.exe" --try stretch
```
Muestra un aviso ya mismo, para ver cómo es. Valores: `eyes`, `stretch`, `water` o `posture`.

La variable de entorno `RESPIRO_DATA` hace que la app use otra carpeta de datos (por ejemplo, para llevarla en un USB).

### Vista previa sin administrador

La configuración `Preview` compila Respiro sin pedir administrador y **sin tocar nada del sistema**:

- usa un archivo `hosts` de prueba en `%TEMP%\respiro-preview-hosts`;
- copia la extensión a `%TEMP%`;
- no instala certificados.

```powershell
dotnet build src\Respiro -c Preview -o "$env:TEMP\respiro-preview"
```

```powershell
& "$env:TEMP\respiro-preview\Respiro.exe" --shot docs\capturas
```
Genera capturas de todas las pantallas (84), en los dos temas y los dos idiomas, con datos de demostración.

```powershell
& "$env:TEMP\respiro-preview\Respiro.exe" --selftest-redirect "$env:TEMP\selftest.txt"
```
Prueba la redirección de punta a punta sin instalar nada: servidor, cadena del certificado, *Name Constraints*, destinos válidos, predeterminados y archivo `hosts`.

## Compilar desde el código

```powershell
dotnet publish src\Respiro -c Release -o app
```

Es C# con WPF sobre .NET 10 y no usa ningún paquete NuGet. Las cifras usan la fuente **JetBrains Mono**, incluida en la app con su licencia libre (SIL Open Font License 1.1, en `app\licenses`). El icono de la app (el anillo de luz, igual que el reloj de enfoque) y los de la extensión se generan con:

```powershell
powershell -ExecutionPolicy Bypass -File tools\make-icon.ps1
```

Estructura:

- `src/Respiro/Core`: el motor de recordatorios, los ajustes, las estadísticas, los textos ES/EN, el tema y el inicio con Windows.
- `src/Respiro/Block`: el bloqueo de webs que venía de Umbral.
  - `HostsBlocker`: el archivo `hosts`.
  - `Redirector`, `RedirectServer` y `LocalCa`: la redirección y su certificado.
  - `BrowserExtension` y `Extension/`: la extensión para páginas concretas.
  - `Favicons` y `Net`: los iconos de cada web.
  - `Blocker`: el servicio que lo coordina todo.
- `src/Respiro/UI`: ventanas, páginas (Hoy, Recordatorios, Bloqueo, Ajustes), controles dibujados y modo de capturas.
- `DESIGN.md`: el sistema visual Boreal.
- `PRODUCT.md`: el propósito y los principios del producto.
- `docs/propuestas/`: las propuestas de rediseño que llevaron a Boreal.

## Verificación

- **Capturas:** las 84 de `docs/capturas/` las genera la propia app, en tema claro y oscuro y en español e inglés. Cubren:
  - Bloqueo activado y desactivado;
  - la frase de desbloqueo;
  - el editor de un sitio y la guía de la extensión;
  - el widget con la lista de sitios;
  - el menú del clic derecho de la bandeja;
  - Ajustes completo.
- **Autoprueba de la redirección:** sus 16 comprobaciones pasan.
- **Arranque en vista previa:** importa la lista de Umbral y escribe la sección correcta en el `hosts` de prueba, respetando las líneas que ya había. Deja fuera los sitios desactivados, manda las páginas concretas a la extensión y copia la extensión con sus reglas.
- **Recordatorios:** probados en vivo antes de unir Umbral, con icono en la bandeja, widget, tarjeta de vista, aviso de agua y descanso a pantalla completa.

### Lo que no se ha verificado

- **La versión con administrador escribiendo el `hosts` real de Windows.** No la he ejecutado, para no tocar tu sistema. El código es el de Umbral, probado en vista previa con un archivo de prueba.
- **La redirección con el certificado instalado de verdad** en Windows y en un navegador. La autoprueba la valida sin instalar nada.
- **La extensión en un navegador real.** Solo se cambió su marca y el estilo de su página de bloqueo, no su lógica.
- **La tarea de inicio con Windows** del Programador de tareas, y la convivencia con Umbral si este sigue instalado y arrancando.
- **Un día real completo:** el paso de la medianoche y la suspensión del equipo.
- **El sonido**, la navegación con teclado y lectores de pantalla, y los monitores con escalados distintos.
