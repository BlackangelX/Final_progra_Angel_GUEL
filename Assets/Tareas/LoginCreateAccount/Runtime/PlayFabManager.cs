using System;
using System.Threading.Tasks;
using PlayFab;
using PlayFab.ClientModels;
using UnityEngine;

public class PlayFabManager : MonoBehaviour
{
    private const string HelloWorldFunction = "helloWorld";
    private const string GetFinalDataFunction = "obtenerDatosFinales";
    private const string SaveColorFunction = "guardarColorPersonaje";
    private const string UpdateProgressFunction = "actualizarProgresoFinal";

    [Header("Tarea 07 - Argumentos")]
    [SerializeField] private string textoArgumento = "Hola desde Unity";
    [SerializeField] private int numeroArgumento = 10;
    [SerializeField] private bool boolArgumento = true;

    public static FinalPlayerDataResponse CurrentPlayerData { get; private set; } =
        FinalPlayerDataResponse.CreateDefault();

    public static event Action<FinalPlayerDataResponse> PlayerDataChanged;

    [Serializable]
    public sealed class HelloWorldResponse
    {
        public string mensaje;
        public string texto;
        public int numero;
        public bool activo;
    }

    [Serializable]
    public sealed class FinalPlayerDataResponse
    {
        public string mensaje;
        public int nivel;
        public int kills;
        public int muertes;
        public string colorPersonaje;
        public int dataVersion;

        public static FinalPlayerDataResponse CreateDefault()
        {
            return new FinalPlayerDataResponse
            {
                mensaje = "Datos predeterminados.",
                nivel = 1,
                kills = 0,
                muertes = 0,
                colorPersonaje = "Azul",
                dataVersion = 0
            };
        }
    }

    [ContextMenu("Tarea 07/Ejecutar HolaMundo")]
    public async void EjecutarHolaMundo()
    {
        if (!PlayFabClientAPI.IsClientLoggedIn())
        {
            Debug.LogError("Inicia sesión antes de ejecutar HolaMundo.");
            return;
        }

        try
        {
            HelloWorldResponse response = await ExecuteCloudScriptFunctionAsync<HelloWorldResponse>(
                HelloWorldFunction,
                new
                {
                    texto = textoArgumento,
                    numero = numeroArgumento,
                    activo = boolArgumento
                });
            Debug.Log($"CloudScript HolaMundo: {response.mensaje}");
        }
        catch (Exception exception)
        {
            Debug.LogException(exception);
        }
    }

    public static async Task<FinalPlayerDataResponse> CargarDatosFinalesAsync()
    {
        EnsureLoggedIn();
        FinalPlayerDataResponse response = await ExecuteCloudScriptFunctionAsync<FinalPlayerDataResponse>(
            GetFinalDataFunction,
            new { });
        SetCurrentData(response);
        Debug.Log(
            $"Datos PlayFab cargados -> Nivel: {response.nivel}, Kills: {response.kills}, " +
            $"Muertes: {response.muertes}, Color: {response.colorPersonaje}");
        return response;
    }

    public static async Task<FinalPlayerDataResponse> GuardarColorPersonajeAsync(string color)
    {
        EnsureLoggedIn();
        FinalPlayerDataResponse response = await ExecuteCloudScriptFunctionAsync<FinalPlayerDataResponse>(
            SaveColorFunction,
            new { colorPersonaje = NormalizeColor(color) });
        SetCurrentData(response);
        Debug.Log($"Color guardado por CloudScript: {response.colorPersonaje}");
        return response;
    }

    public static async Task<FinalPlayerDataResponse> RegistrarResultadoPartidaAsync(
        int killsConseguidas,
        int muertesSufridas)
    {
        EnsureLoggedIn();
        FinalPlayerDataResponse response = await ExecuteCloudScriptFunctionAsync<FinalPlayerDataResponse>(
            UpdateProgressFunction,
            new
            {
                killsConseguidas = Mathf.Max(0, killsConseguidas),
                muertesSufridas = Mathf.Max(0, muertesSufridas)
            });
        SetCurrentData(response);
        Debug.Log(
            $"Progreso guardado por CloudScript -> Nivel: {response.nivel}, Kills: {response.kills}, " +
            $"Muertes: {response.muertes}");
        return response;
    }

    public static int ColorToIndex(string color)
    {
        switch (NormalizeColor(color))
        {
            case "Rojo": return 1;
            case "Verde": return 2;
            case "Amarillo": return 3;
            default: return 0;
        }
    }

    public static string ColorFromIndex(int index)
    {
        switch (Mathf.Clamp(index, 0, 3))
        {
            case 1: return "Rojo";
            case 2: return "Verde";
            case 3: return "Amarillo";
            default: return "Azul";
        }
    }

    private static string NormalizeColor(string color)
    {
        if (string.Equals(color, "Rojo", StringComparison.OrdinalIgnoreCase)) return "Rojo";
        if (string.Equals(color, "Verde", StringComparison.OrdinalIgnoreCase)) return "Verde";
        if (string.Equals(color, "Amarillo", StringComparison.OrdinalIgnoreCase)) return "Amarillo";
        return "Azul";
    }

    private static void EnsureLoggedIn()
    {
        if (!PlayFabClientAPI.IsClientLoggedIn())
        {
            throw new InvalidOperationException("Debes iniciar sesión antes de usar PlayFab.");
        }
    }

    private static void SetCurrentData(FinalPlayerDataResponse response)
    {
        if (response == null)
        {
            return;
        }

        response.nivel = Mathf.Max(1, response.nivel);
        response.kills = Mathf.Max(0, response.kills);
        response.muertes = Mathf.Max(0, response.muertes);
        response.colorPersonaje = NormalizeColor(response.colorPersonaje);
        CurrentPlayerData = response;
        PlayerDataChanged?.Invoke(CurrentPlayerData);
    }

    private static async Task<TResponse> ExecuteCloudScriptFunctionAsync<TResponse>(
        string functionName,
        object functionParameter)
        where TResponse : class
    {
        var request = new ExecuteCloudScriptRequest
        {
            FunctionName = functionName,
            FunctionParameter = functionParameter,
            GeneratePlayStreamEvent = true,
            RevisionSelection = CloudScriptRevisionOption.Live
        };

        ExecuteCloudScriptResult result = await ExecuteCloudScriptAsync<TResponse>(request);
        if (result.Error != null)
        {
            throw new InvalidOperationException(
                $"CloudScript falló: {result.Error.Error} - {result.Error.Message}");
        }

        if (!(result.FunctionResult is TResponse response))
        {
            throw new InvalidOperationException(
                $"CloudScript no devolvió una respuesta válida para {functionName}.");
        }

        return response;
    }

    private static Task<ExecuteCloudScriptResult> ExecuteCloudScriptAsync<TResponse>(
        ExecuteCloudScriptRequest request)
        where TResponse : class
    {
        var completion = new TaskCompletionSource<ExecuteCloudScriptResult>(
            TaskCreationOptions.RunContinuationsAsynchronously);

        PlayFabClientAPI.ExecuteCloudScript<TResponse>(
            request,
            result => completion.TrySetResult(result),
            error => completion.TrySetException(
                new InvalidOperationException(error.GenerateErrorReport())));

        return completion.Task;
    }
}
