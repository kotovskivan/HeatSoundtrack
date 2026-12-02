HEAT SOUNDTRACK  v1.0.1
Tus propias canciones en Need for Speed Heat — como pistas nuevas, junto a las del juego.
Herramienta gratuita hecha por fans: Kitivski + Claude. SIN relación con Electronic Arts ni Ghost Games.

English — README.txt junto al programa.
Traducciones hechas con IA (Claude).

=====================================================================
NOVEDADES DE 1.0.1
  - Modo "Compatible con UNITE": funciona con el Frosty Mod Manager 1.0.6.x oficial,
    el que usa UNITE Heat — mira "UNITE Y FROSTY 1.0.6.x OFICIAL" más abajo.
  - Intro al iniciar; "Ajustes" arriba a la derecha: idioma, animaciones, intro, carpetas, navegador, ayuda, créditos.
  - Un panel sobre la lista: búsqueda, orden, artista, filtro, vista. "Seleccionar" varias canciones →
    "Acciones con seleccionadas": dónde suena, activar / desactivar en todas partes,
    "Volumen y transiciones…" para todas a la vez, borrar.
  - "Animaciones: sí / no". "Borrar" o "Borrar del todo" (a la Papelera).
    El programa pregunta si lo cierras con una canción sin guardar.
  - Corregido: un emoji en el título de una canción ya no rompe el mod; una canción de YouTube borrada
    se puede volver a descargar; ventanas claras en vez de errores (canción de más de 20 min, clave de Frosty rota,
    carpeta de solo lectura, enlace a un canal de YouTube, enlace de Spotify, sin internet).
  - yt-dlp 2026.11.23. Gracias a Gato Informático y MtheAX.
  Actualizar desde 1.0: descomprime 1.0.1 en una carpeta nueva, copia las carpetas "data" y "Music" de la antigua
  y pulsa CREAR MOD otra vez.

QUÉ HACE
  - Activa/desactiva las pistas del juego: garaje, ciudad de día, ciudad de noche, carreras de día, carreras de noche.
  - Añade tus propias canciones (mp3, flac, wav, ogg, m4a) como pistas NUEVAS y marca dónde suena cada una.
    Las pistas del juego se quedan como están.
  - Canciones de YouTube / YT Music: el enlace de una canción, playlist o álbum, varios enlaces a la vez o una lista .txt.
    Si el enlace es un videoclip, el programa toma la misma canción de YT Music — sin las intros ni los sketches del vídeo.
  - Spotify: el enlace de una canción, álbum o playlist (hasta 100 canciones por enlace; una playlist más grande, como archivo .csv de exportify.app).
    De Spotify solo se toma la lista — las canciones se descargan de YT Music.
  - Salida de la carrera con tu canción: marca el drop — los planos de la escena y la cuenta atrás 3-2-1 suenan sobre tu canción y el drop golpea justo después del GO!. El programa puede encontrar el drop solo.
  - Salida del garaje: una bandera en la onda — desde dónde suena la canción cuando sales del garaje. Si no la tocas, el programa toma la parte más fuerte.
  - Volumen de cada canción: 0–300 %, «Auto» y protección contra saturación.
  - «Sin narrador»: Ana, las charlas al volante y el narrador del menú se callan; las cinemáticas quedan intactas.
  - Perfiles: distintos conjuntos de pistas, se cambian con un clic.
  - Crea UN solo mod para Frosty Mod Manager. Los archivos del juego no se modifican.
  - La ventana habla 14 idiomas.

NECESITAS
  - Windows 10 u 11 (Microsoft Edge viene integrado — la ventana lo usa).
  - Need for Speed Heat (Steam o EA app).
  - Frosty Mod Manager, la versión de HarGabt para NFS Heat:
    https://github.com/HarGabt/FrostyToolsuite/releases
    Ábrelo una vez y elige el juego antes de usar esta herramienta.
    La primera vez te pide la clave de cifrado del juego — NFS Heat Frosty Key (Nexus Mods).
    https://www.nexusmods.com/needforspeedheat/mods/74   (NFSHEAT.key -> Frosty Mod Manager\)
    En su primer Launch (y después de borrar la carpeta ModData) Frosty pide permisos de administrador
    para crear enlaces a los datos del juego ("New installation detected") — es normal, acéptalo.

CÓMO SE USA
  1. Descomprime el zip ENTERO en una carpeta normal (Escritorio, Documentos, D:\Mods…),
     no en Program Files.
  2. Abre "Heat Soundtrack.exe".
  3. Elige el idioma y acepta las condiciones. El primer inicio lee el juego — unos minutos, solo una vez.
  4. + AÑADIR CANCIÓN → elige un archivo → marca dónde suena → Guardar.
     O ▶ DESDE YT MUSIC → pega un enlace (canción, playlist, álbum) → Descargar.
     Todas las canciones están en la carpeta "Music" junto al programa, cada una en su carpeta numerada:
     Music\1\, Music\2\… — el orden de la ventana. + AÑADIR CANCIÓN crea la siguiente carpeta por sí solo.
     A mano: una carpeta numerada nueva con el archivo de la canción + una imagen (jpg, png) para la portada.
     Borras una carpeta — la canción desaparece del programa.
     Imagen: cualquier nombre si es la única en la carpeta; varias — gana cover.jpg. Cualquier tamaño.
     La portada es solo para el programa: no va al mod ni al juego (Heat no tiene portadas de canciones).
  5. CREAR MOD. El mod aparece en la lista de Frosty Mod Manager.
  6. En Frosty Mod Manager: marca "Heat Soundtrack", desactiva otros mods de música y pulsa Launch.

UNITE Y FROSTY 1.0.6.x OFICIAL
  UNITE Heat funciona con el Frosty Mod Manager 1.0.6.x oficial. Esa versión no sabe añadir canciones nuevas a Heat,
  así que con ella el programa activa "Compatible con UNITE" solo y crea el mod de otra forma:
  - cada canción tuya ocupa el lugar de una pista del juego — cuántas quedan lo muestra el contador bajo el interruptor;
  - el sonido de las canciones va en lugar de las frases al conducir en otros idiomas —
    esos idiomas se callan al conducir (el inglés no);
  - si UNITE está en la carpeta Mods de Frosty, las listas de música se construyen sobre él:
    los nombres de pistas y las canciones que añade UNITE se quedan.
  Heat de Steam: usa Frosty 1.0.6.3 — el 1.0.6.2 no abre la versión de Steam del juego.
  En Frosty Mod Manager pon "Heat Soundtrack" DEBAJO de UNITE (modo "List", el predeterminado;
  en modo "Priority" — encima). Deja UNITE activado.
  Sin UNITE es mejor la versión de HarGabt: las canciones se añaden junto a las pistas del juego, no en su lugar.
  Probado en el juego: Frosty Mod Manager 1.0.6.3 + UNITE Heat 3.5.

SOLO SIN CONEXIÓN
  Los mods son para el modo un jugador. Antes de jugar Online, abre el juego sin mods.
  Jugar Online con mods puede costarte un baneo de la cuenta EA.

"WINDOWS PROTEGIÓ SU PC" / "EDITOR DESCONOCIDO"
  El programa no está firmado con un certificado de pago, por eso Windows SmartScreen avisa.
  Haz clic en "Más información" → "Ejecutar de todas formas". El código fuente está en la carpeta "source".

QUÉ HAY EN LA CARPETA
  Heat Soundtrack.exe      el programa
  app\web                  la ventana (páginas, textos en 14 idiomas)
  app\frosty               bibliotecas de Frosty Toolsuite — leen el juego, escriben el mod (GPL v3)
  app\encoder              codificador de audio de EA, del plugin Sound Editor de Frosty Editor
  app\yt-dlp.exe           descarga canciones de YouTube / YT Music (Unlicense)
  source\                  código fuente de este programa (GPL v3)
  README\                  este texto en otros idiomas
  data\                    se crea en el primer inicio: tus ajustes, canciones, imágenes leídas de TU juego, log
  Music\                   tus canciones, cada una en su carpeta numerada: archivo, portada, song.json (artista, título)
  THIRD-PARTY.txt          qué usamos, autores, licencias, enlaces
  No se incluye ningún archivo del juego ni de EA: los fondos se leen de tu propio juego.

SI ALGO NO FUNCIONA
  - El log está en data\log.txt (botón "Log" en la ventana).
  - Tras una actualización del juego: la herramienta vuelve a leer el juego sola. Si al crear el mod sale
    "El juego ha cambiado" — busca una versión más nueva de la herramienta.
  - Para empezar de cero: cierra el programa y borra la carpeta "data".

ELIMINAR
  Desactiva el mod en Frosty Mod Manager y borra la carpeta del programa.

---------------------------------------------------------------------
Need for Speed y NFS Heat son marcas comerciales de Electronic Arts Inc.
Esta herramienta no ha sido creada, aprobada ni respaldada por Electronic Arts ni por Ghost Games.
Créditos y licencias: THIRD-PARTY.txt y el botón "Créditos" del programa.
