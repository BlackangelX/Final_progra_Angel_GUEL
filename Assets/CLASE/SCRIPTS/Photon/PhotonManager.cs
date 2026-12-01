using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Fusion;
using Fusion.Sockets;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Callback: Un metodo que se pasa a otra como argumento. Existe una funcion receptora que se ejecuta mas tarde. 
/// Su funcion principal es indicar que hacer justo despues de que concluya un proceso.
/// 
/// NetworkBehaviour lo que hace es exactamente lo mismo que el monobehaviour, pero, tomando en cuenta
/// que realizará funciones de red
/// </summary>
public class PhotonManager : MonoBehaviour, INetworkRunnerCallbacks
{
    public const string LobbyName = "Lobby de Proyecto Final";

    /// <summary>
    /// El Runner es el componente mas importante de photon, porque es el que manda a llamar la API. Es el que nos conecta con el servidor o host
    /// </summary>
    private NetworkRunner runner;

    [SerializeField] private UnityEvent onPlayerJoined;

    [SerializeField] private NetworkPrefabRef playerPrefab; // El prefab del player es un objeto importante. Lo que guarda es el ID
    [SerializeField] private Text matchMessage;
    [Min(0f)] [SerializeField] private float killFeedDuration = 2.5f;

    [SerializeField] private Dictionary<PlayerRef, NetworkObject> players = new Dictionary<PlayerRef, NetworkObject>(); // Este diccionario me va a servir para tener todos los jugadores que hay en la partida guardados
    private readonly HashSet<PlayerRef> displayedDeaths = new HashSet<PlayerRef>();
    private float messageHideTime;
    private bool finalMessageShown;
    private CameraController localCameraController;
    private bool isLobbyConnected;
    private bool connectionInProgress;
    private readonly List<SessionInfo> cachedSessions = new List<SessionInfo>();
    private bool isInMatch;

    public NetworkRunner Runner => runner;
    public bool IsInMatch => isInMatch;

    public event Action<List<SessionInfo>> SessionListChanged;
    public event Action<string> ConnectionMessageChanged;

    private void Awake() // es lo primero que sucede al cargar la escena
    {
        Debug.Log("Awake");
        runner = GetComponent<NetworkRunner>();
    }

    private void Start() // Cuando inicia el script
    {
        Debug.Log("Start");
        runner.AddCallbacks(this); // Este runner va a tener vinculadas las callbacks de este script
    }

    private void Update()
    {
        if (runner == null || !runner.IsRunning || matchMessage == null)
        {
            return;
        }

        foreach (MovementController player in FindObjectsByType<MovementController>(FindObjectsSortMode.None))
        {
            if (player.MatchEnded && !finalMessageShown)
            {
                ShowMessage(
                    $"¡Equipo {player.WinningTeam} ganó! Jugador {player.Winner.PlayerId} dio el punto final.",
                    false);
                finalMessageShown = true;
                return;
            }

            if (!finalMessageShown && player.IsOutOfHealth && !player.LastAttacker.IsNone && displayedDeaths.Add(player.Object.InputAuthority))
            {
                ShowMessage($"Jugador {player.LastAttacker.PlayerId} mató a Jugador {player.Object.InputAuthority.PlayerId}", true);
            }
        }

        if (!finalMessageShown && matchMessage.gameObject.activeSelf && Time.time >= messageHideTime)
        {
            matchMessage.gameObject.SetActive(false);
        }
    }

    private void ShowMessage(string message, bool hideAutomatically)
    {
        matchMessage.text = message;
        matchMessage.gameObject.SetActive(true);
        messageHideTime = hideAutomatically ? Time.time + killFeedDuration : float.PositiveInfinity;
    }

    // Tarea asincrona que nos inicia la partida
    private async Task<StartGameResult> StartGame(
        GameMode mode,
        string sessionName,
        int playerCount = 2,
        bool isVisible = true)
    {
        if (connectionInProgress)
        {
            ConnectionMessageChanged?.Invoke("Ya hay una conexión en proceso...");
            return default;
        }

        connectionInProgress = true;
        ConnectionMessageChanged?.Invoke("Conectando...");
        try
        {
            StartGameResult result = await runner.StartGame(new StartGameArgs()
            {
                GameMode = mode,
                SessionName = sessionName,
                PlayerCount = Mathf.Clamp(playerCount, 2, 10),
                IsVisible = isVisible,
                IsOpen = true,
                CustomLobbyName = LobbyName
            });

            ConnectionMessageChanged?.Invoke(result.Ok
                ? "Conexión completada."
                : BuildConnectionError("No fue posible entrar a la partida", result));

            isInMatch = result.Ok;

            return result;
        }
        catch (Exception exception)
        {
            Debug.LogException(exception);
            ConnectionMessageChanged?.Invoke($"Error de conexión: {exception.Message}");
            return default;
        }
        finally
        {
            connectionInProgress = false;
        }
    }

    public async void StartGameAsHost()
    {
        await StartGame(GameMode.Host, GenerateSessionName());
    }

    public async void StartGameAsClient()
    {
        JoinQuickMatch();
    }

    public async void CreateRandomGame()
    {
        await StartGame(GameMode.Host, GenerateSessionName(), 2, true);
    }

    public async void JoinQuickMatch()
    {
        if (!await ConnectToServerLobby())
        {
            ConnectionMessageChanged?.Invoke("No fue posible consultar las partidas rápidas.");
            return;
        }

        SessionInfo session = cachedSessions.FirstOrDefault(candidate =>
            candidate.IsVisible && candidate.IsOpen && candidate.PlayerCount < candidate.MaxPlayers);
        if (session == null || string.IsNullOrWhiteSpace(session.Name))
        {
            ConnectionMessageChanged?.Invoke("No hay partidas con espacio. Crea una nueva.");
            return;
        }

        await StartGame(GameMode.Client, session.Name);
    }

    public async Task<bool> ConnectToServerLobby()
    {
        if (isLobbyConnected)
        {
            return true;
        }

        if (connectionInProgress)
        {
            ConnectionMessageChanged?.Invoke("Ya hay una conexión en proceso...");
            return false;
        }

        connectionInProgress = true;
        ConnectionMessageChanged?.Invoke("Conectando a Photon...");
        try
        {
            StartGameResult result = await runner.JoinSessionLobby(
                SessionLobby.Custom,
                LobbyName);

            isLobbyConnected = result.Ok;
            ConnectionMessageChanged?.Invoke(result.Ok
                ? "Conectado."
                : BuildConnectionError("No fue posible conectar con Photon", result));

            return result.Ok;
        }
        catch (Exception exception)
        {
            Debug.LogException(exception);
            isLobbyConnected = false;
            ConnectionMessageChanged?.Invoke($"Error de conexión: {exception.Message}");
            return false;
        }
        finally
        {
            connectionInProgress = false;
        }
    }

    public async void EnterServerBrowser()
    {
        ConnectionMessageChanged?.Invoke("Buscando servidores...");

        if (!await ConnectToServerLobby())
        {
            ConnectionMessageChanged?.Invoke("No fue posible consultar los servidores.");
            return;
        }

        SessionListChanged?.Invoke(new List<SessionInfo>(cachedSessions));
    }

    public async void CreateNamedGame(string sessionName, int playerCount, bool isPrivate)
    {
        string cleanName = sessionName == null ? string.Empty : sessionName.Trim();
        if (string.IsNullOrEmpty(cleanName))
        {
            ConnectionMessageChanged?.Invoke("Escribe un nombre para la partida.");
            return;
        }

        await StartGame(
            GameMode.Host,
            cleanName,
            Mathf.Clamp(playerCount, 2, 10),
            !isPrivate);
    }

    public async void JoinNamedGame(string sessionName)
    {
        string cleanName = sessionName == null ? string.Empty : sessionName.Trim();
        if (string.IsNullOrEmpty(cleanName))
        {
            ConnectionMessageChanged?.Invoke("Escribe el nombre de la partida.");
            return;
        }

        await StartGame(GameMode.Client, cleanName);
    }

    private static string BuildConnectionError(string fallback, StartGameResult result)
    {
        return string.IsNullOrWhiteSpace(result.ErrorMessage)
            ? $"{fallback}."
            : $"{fallback}: {result.ErrorMessage}";
    }

    private static string GenerateSessionName()
    {
        const string characters = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
        char[] name = new char[6];
        for (int i = 0; i < name.Length; i++)
        {
            name[i] = characters[UnityEngine.Random.Range(0, characters.Length)];
        }
        return new string(name);
    }

    public async void ReturnToMainMenu()
    {
        MenuUIController.ResumeAuthenticatedSession = true;
        if (runner != null && runner.IsRunning)
        {
            await runner.Shutdown();
        }
        SceneManager.LoadScene("SampleScene");
    }

    public void ExitGame()
    {
        Application.Quit();
    }

    #region Metodos de Photon

    // Cuando un jugador entra a la partida
    // PlayerRef es un id que nos dice a cual jugador se refiere
    public void OnPlayerJoined(NetworkRunner runner, PlayerRef player) // OnPlayerJoined recibe como parametro el jugador exacto que entró a la partida
    {
        // El InputAuthority es el jugador/cliente en su propia computadora. Es para el jugador local
        if (runner.IsServer) // El StateAuthority es el host/server
        {
            int spawnIndex = players.Count;
            int team = spawnIndex % 2 + 1;
            int teamSlot = spawnIndex / 2;
            float x = team == 1 ? -5f : 5f;
            float z = (teamSlot - 2) * 2.5f;
            Vector3 spawnPosition = new Vector3(x, 0f, z);
            NetworkObject playerObject = runner.Spawn(playerPrefab, spawnPosition, Quaternion.identity, player);
            players[player] = playerObject; // Añado a mi jugador a la lista de jugadores
            runner.SetPlayerObject(player, playerObject);
            playerObject.GetComponent<MovementController>().SetTeam(team);
        }

        onPlayerJoined?.Invoke(); // Me apago el canvas
        FindFirstObjectByType<MenuUIController>()?.HideAll();
    }

    // Cuando un jugador se sale
    public void OnPlayerLeft(NetworkRunner runner, PlayerRef player)
    {
        if (players.ContainsKey(player))
        {
            runner.Despawn(players[player]);
            players.Remove(player);
        }

        ConnectionMessageChanged?.Invoke(
            runner.ActivePlayers.Count() < 2
                ? "El otro jugador salió. Esperando un nuevo oponente..."
                : "Un jugador salió de la partida.");
    }

    // 🔽 Ocultamos las advertencias falsas UNT0006 analizadas por Visual Studio
#pragma warning disable UNT0006

    // Firma clásica para tu entorno
    public void OnConnectedToServer(NetworkRunner runner)
    {
    }

    // Cuando te intentas conectar pero no lo logra
    public void OnConnectFailed(NetworkRunner runner, NetAddress remoteAddress, NetConnectFailedReason reason)
    {
        isLobbyConnected = false;
        Debug.LogError($"No fue posible conectar a {remoteAddress}: {reason}");
        ConnectionMessageChanged?.Invoke($"No fue posible conectar: {reason}");
    }

    // Cuando empieza a intentar conectarte al servidor
    public void OnConnectRequest(NetworkRunner runner, NetworkRunnerCallbackArgs.ConnectRequest request, byte[] token)
    {
    }

    // Firma corregida con NetDisconnectReason para solucionar el error CS0535 definitivo
    public void OnDisconnectedFromServer(NetworkRunner runner, NetDisconnectReason reason)
    {
        isLobbyConnected = false;
        cachedSessions.Clear();
        isInMatch = false;
        ConnectionMessageChanged?.Invoke($"Desconectado del host: {reason}");
    }

#pragma warning restore UNT0006 // 🔼 Reactivamos el análisis normal del compilador

    // Cuando alguien se sale de la partida y tienes activada la migracion de host
    public void OnHostMigration(NetworkRunner runner, HostMigrationToken hostMigrationToken)
    {
    }

    /// <summary>
    /// Photon debe de evaluar todos los inputs que realiza el usuario
    /// 
    /// Estos inputs photon los recibe como un struct, esto nosotros lo podemos saber
    /// gracias a que el callback que recibe OnInput, recibe de parametro un struct de tipo
    /// NetworkInput
    /// </summary>
    public void OnInput(NetworkRunner runner, NetworkInput input)
    {
        if (localCameraController == null)
        {
            NetworkObject localPlayer = runner.GetPlayerObject(runner.LocalPlayer);
            localCameraController = localPlayer != null
                ? localPlayer.GetComponentInChildren<CameraController>()
                : null;
        }

        NetworkInfoData data = new NetworkInfoData()
        {
            movementAxis = InputManager.Instance.GetMoveInput(),
            runInputPressed = InputManager.Instance.WasRunInputPressed(),
            movingBackwards = InputManager.Instance.IsMovingBackwards(),
            movingOnXAxis = InputManager.Instance.IsMovingOnXAxis(),
            moveInputPressed = InputManager.Instance.IsMoveInputPressed(),
            mousePos = InputManager.Instance.GetMouseDelta(),
            lookRotation = localCameraController != null ? localCameraController.LookRotation : Vector2.zero,
            isShooting = InputManager.Instance.IsShooting(),
            isMeleeAttacking = InputManager.Instance.IsMeleeAttacking()
        };

        input.Set(data);
    }

    // Cuando se intenta mandar un input pero se pierde paquete
    public void OnInputMissing(NetworkRunner runner, PlayerRef player, NetworkInput input)
    {
    }

    // Cuando carga una escena
    public void OnSceneLoadDone(NetworkRunner runner)
    {
    }

    // Cuando empieza a cargar una escena
    public void OnSceneLoadStart(NetworkRunner runner)
    {
    }

    // Cuando se crea una nueva partida y cuando se termina o elimina una partida, funciona tanto para publicas como privadas
    public void OnSessionListUpdated(NetworkRunner runner, List<SessionInfo> sessionList)
    {
        cachedSessions.Clear();
        cachedSessions.AddRange(sessionList);
        SessionListChanged?.Invoke(new List<SessionInfo>(cachedSessions));
    }

    // Cuando el host o el server le damos en apagar
    public void OnShutdown(NetworkRunner runner, ShutdownReason shutdownReason)
    {
        isLobbyConnected = false;
        cachedSessions.Clear();
        bool wasInMatch = isInMatch;
        isInMatch = false;

        if (shutdownReason != ShutdownReason.Ok && wasInMatch)
        {
            ConnectionMessageChanged?.Invoke($"La partida terminó porque el host se desconectó: {shutdownReason}");
        }
    }

    #endregion

    #region Callbacks de Red Obligatorias (Limpias de Excepciones)
    public void OnCustomAuthenticationResponse(NetworkRunner runner, Dictionary<string, object> data)
    {
    }

    public void OnObjectEnterAOI(NetworkRunner runner, NetworkObject obj, PlayerRef player)
    {
    }

    public void OnObjectExitAOI(NetworkRunner runner, NetworkObject obj, PlayerRef player)
    {
    }

    public void OnReliableDataProgress(NetworkRunner runner, PlayerRef player, ReliableKey key, float progress)
    {
    }

    public void OnReliableDataReceived(NetworkRunner runner, PlayerRef player, ReliableKey key, ArraySegment<byte> data)
    {
    }

    public void OnUserSimulationMessage(NetworkRunner runner, SimulationMessagePtr message)
    {
    }
    #endregion
}
