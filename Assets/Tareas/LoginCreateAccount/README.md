# TAREAS 04 Y 07 - Login, Create Account y argumentos de CloudScript

Escena: `Assets/Tareas/LoginCreateAccount/Scenes/Tarea04_LoginCreateAccount.unity`

## Contenido

- Panel de inicio de sesión con correo, contraseña y navegación a Crear Cuenta.
- Panel de creación de cuenta con correo, usuario, contraseña y navegación a Login.
- Registro real mediante `PlayFabClientAPI.RegisterPlayFabUser`.
- Inicio de sesión real mediante `PlayFabClientAPI.LoginWithEmailAddress`.
- Conversión de callbacks a tareas con `TaskCompletionSource` y consumo mediante `async/await`.
- Canvas configurado con `Scale With Screen Size` y resolución de referencia 1920 x 1080.
- Llamada manual a `helloWorld` desde el menú contextual del componente.
- Tres argumentos de tipos distintos: `string`, `int` y `bool`.
- CloudScript modifica los tres valores y devuelve un solo mensaje con los resultados.

## Configuración necesaria

El proyecto está configurado con el título `PrograOnline2` (`1547AB`) tanto en la escena como en `PlayFabSharedSettings`. En PlayFab, `helloWorld` está publicado en la revisión `Live`.

## Prueba de la Tarea 07

1. Abre la escena y presiona Play.
2. Inicia sesión con una cuenta de ese título.
3. En la jerarquía, selecciona `PlayFab Login Controller`.
4. Abre el menú contextual del componente `PlayFabLoginController`.
5. Ejecuta `Tarea 07/Ejecutar HolaMundo`.
6. Comprueba en la consola el mensaje devuelto con el texto, número y booleano modificados.

La ejecución no se dispara automáticamente después del login, como pide la rúbrica.

Para reconstruir la escena desde el editor usa:

`Tareas > Login & Create Account > Construir escena`
