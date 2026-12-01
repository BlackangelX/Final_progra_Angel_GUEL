# Neon Arena — proyecto final multijugador

Juego de disparos multijugador desarrollado en Unity 6 con Photon Fusion y PlayFab.

## Ciclo de juego

1. Portada de inicio que acepta teclado, clic o control.
2. Pantalla de carga mientras se conecta al lobby de Photon.
3. Inicio de sesión o creación de cuenta con PlayFab.
4. Menú principal con partida de nombre aleatorio, partida rápida y buscador de sesiones.
5. Sala de espera hasta reunir un mínimo de dos jugadores.
6. Partida por equipos con puntuación sincronizada, ganador y perdedor.
7. Regreso obligatorio al menú o salida del juego.

## Funcionalidades de la rúbrica

- Lista de sesiones públicas con nombre, jugadores actuales, capacidad y botón para entrar.
- Creación de sesiones personalizadas de 2 a 10 jugadores.
- Partida rápida y creación automática con nombre aleatorio de seis caracteres.
- Preparado para equipos y más de dos participantes.
- HUD sincronizado para salud, puntuación y resultado de todos los jugadores.
- Mensajes de carga, espera y errores de autenticación, conexión o salida del anfitrión.
- Datos persistentes de PlayFab: nivel, kills, muertes y color del personaje.
- Lectura y escritura de datos exclusivamente mediante CloudScript.
- CloudScript incluido en `Assets/Tareas/LoginCreateAccount/CloudScript/helloWorld.js`.

## Requisitos

- Unity `6000.1.1f1`.
- Conexión a Internet para Photon Fusion y PlayFab.
- Revisión de CloudScript publicada en el título de PlayFab configurado en el proyecto.

## Cómo probar

1. Abrir dos copias del ejecutable.
2. Iniciar sesión con dos cuentas diferentes.
3. En el primer cliente crear o iniciar una partida.
4. En el segundo cliente usar partida rápida o el buscador de sesiones.
5. Jugar hasta alcanzar la puntuación objetivo y comprobar el guardado del progreso.

## Controles

- Movimiento: `WASD`.
- Cámara: mouse.
- Disparo y acciones: controles configurados en el Input System del proyecto.

Escena inicial: `Assets/Scenes/SampleScene.unity`.
