using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Fusion;
using PlayFab;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class MenuUIController : MonoBehaviour
{
    private const string LoginSceneName = "inicio y creacion de cuenta";
    private const string StartPrompt = "PRESIONA CUALQUIER TECLA PARA INICIAR";

    public static bool ResumeAuthenticatedSession { get; set; }

    [Header("Pantallas")]
    [SerializeField] private GameObject startPanel;
    [SerializeField] private GameObject mainMenuPanel;
    [SerializeField] private GameObject serverListPanel;
    [SerializeField] private GameObject createMatchPanel;
    [SerializeField] private GameObject joinMatchPanel;

    [Header("Photon")]
    [SerializeField] private PhotonManager photonManager;

    [Header("Pantalla Start")]
    [SerializeField] private TMP_Text startPromptText;

    [Header("Perfil PlayFab")]
    [SerializeField] private TMP_Text profileText;
    [SerializeField] private TMP_Dropdown colorDropdown;
    [SerializeField] private TMP_Text profileStatusText;

    [Header("Lista de servidores")]
    [SerializeField] private Transform serverContent;
    [SerializeField] private Button serverButtonTemplate;
    [SerializeField] private TMP_Text noServersText;
    [SerializeField] private TMP_Text serverStatusText;

    [Header("Crear partida")]
    [SerializeField] private TMP_InputField createNameInput;
    [SerializeField] private TMP_Dropdown playerCountDropdown;
    [SerializeField] private Toggle privateToggle;
    [SerializeField] private TMP_Text createStatusText;

    [Header("Unirse a partida")]
    [SerializeField] private TMP_InputField joinNameInput;
    [SerializeField] private TMP_Text joinStatusText;

    private bool waitingForStart = true;
    private bool connectionLoopRunning;
    private readonly List<GameObject> generatedServerRows = new List<GameObject>();

    private void OnEnable()
    {
        if (photonManager == null)
        {
            photonManager = FindFirstObjectByType<PhotonManager>();
        }

        if (photonManager != null)
        {
            photonManager.SessionListChanged += RefreshServerList;
            photonManager.ConnectionMessageChanged += ShowConnectionMessage;
        }

        PlayFabLoginController.AuthenticationSucceeded += HandleAuthenticationSucceeded;
        PlayFabManager.PlayerDataChanged += RefreshProfile;
    }

    private void Start()
    {
        Debug.Log("[MenuUI] Mostrando pantalla inicial.");
        if (startPromptText == null && startPanel != null)
        {
            Transform promptTransform = startPanel.transform.Find("PressKeyText");
            startPromptText = promptTransform != null ? promptTransform.GetComponent<TMP_Text>() : null;
        }

        ShowOnly(startPanel);
        SetMessage(startPromptText, StartPrompt);
        SetMessage(serverStatusText, string.Empty);
        SetMessage(createStatusText, string.Empty);
        SetMessage(joinStatusText, string.Empty);
        RefreshProfile(PlayFabManager.CurrentPlayerData);

        if (colorDropdown != null)
        {
            colorDropdown.onValueChanged.AddListener(ChangeCharacterColor);
        }

        if (ResumeAuthenticatedSession && PlayFabClientAPI.IsClientLoggedIn())
        {
            ResumeAuthenticatedSession = false;
            waitingForStart = false;
            ConnectAndContinue(true);
        }
    }

    private void OnDisable()
    {
        if (photonManager != null)
        {
            photonManager.SessionListChanged -= RefreshServerList;
            photonManager.ConnectionMessageChanged -= ShowConnectionMessage;
        }

        PlayFabLoginController.AuthenticationSucceeded -= HandleAuthenticationSucceeded;
        PlayFabManager.PlayerDataChanged -= RefreshProfile;
        if (colorDropdown != null)
        {
            colorDropdown.onValueChanged.RemoveListener(ChangeCharacterColor);
        }
    }

    private void Update()
    {
        if (!waitingForStart || connectionLoopRunning)
        {
            return;
        }

        bool keyboardPressed = Keyboard.current != null && Keyboard.current.anyKey.wasPressedThisFrame;
        bool mousePressed = Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame;
        bool gamepadPressed = Gamepad.current != null && Gamepad.current.buttonSouth.wasPressedThisFrame;
        if (keyboardPressed || mousePressed || gamepadPressed)
        {
            waitingForStart = false;
            ConnectAndContinue(false);
        }
    }

    private async void ConnectAndContinue(bool skipLogin)
    {
        if (connectionLoopRunning)
        {
            return;
        }

        connectionLoopRunning = true;
        while (isActiveAndEnabled)
        {
            SetMessage(startPromptText, "CARGANDO...\nCONECTANDO AL LOBBY DE PHOTON");
            if (photonManager != null && await photonManager.ConnectToServerLobby())
            {
                Debug.Log("[MenuUI] Photon conectado. Abriendo inicio de sesión.");
                connectionLoopRunning = false;
                if (skipLogin && PlayFabClientAPI.IsClientLoggedIn())
                {
                    ShowMainMenu();
                }
                else
                {
                    await OpenLoginSceneAsync();
                }
                return;
            }

            SetMessage(startPromptText, "SIN CONEXIÓN A PHOTON\nREINTENTANDO EN 2 SEGUNDOS...");
            await Task.Delay(2000);
        }

        connectionLoopRunning = false;
    }

    private static async Task OpenLoginSceneAsync()
    {
        Scene loginScene = SceneManager.GetSceneByName(LoginSceneName);
        if (loginScene.isLoaded)
        {
            PrepareLoginScene(loginScene);
            PlayFabLoginController existing = FindFirstObjectByType<PlayFabLoginController>();
            existing?.ShowLoginPanel();
            return;
        }

        AsyncOperation operation = SceneManager.LoadSceneAsync(LoginSceneName, LoadSceneMode.Additive);
        if (operation == null)
        {
            throw new InvalidOperationException("No se pudo abrir la pantalla de inicio de sesión.");
        }

        while (!operation.isDone)
        {
            await Task.Yield();
        }

        loginScene = SceneManager.GetSceneByName(LoginSceneName);
        PrepareLoginScene(loginScene);
        Debug.Log($"[MenuUI] Escena de login cargada: {loginScene.path}");
    }

    private static void PrepareLoginScene(Scene loginScene)
    {
        if (!loginScene.IsValid() || !loginScene.isLoaded)
        {
            return;
        }

        EventSystem primaryEventSystem = EventSystem.current;
        foreach (GameObject root in loginScene.GetRootGameObjects())
        {
            foreach (Canvas canvas in root.GetComponentsInChildren<Canvas>(true))
            {
                canvas.overrideSorting = true;
                canvas.sortingOrder = 100;
            }

            foreach (Camera sceneCamera in root.GetComponentsInChildren<Camera>(true))
            {
                sceneCamera.enabled = false;
            }

            foreach (EventSystem eventSystem in root.GetComponentsInChildren<EventSystem>(true))
            {
                if (primaryEventSystem != null && eventSystem != primaryEventSystem)
                {
                    eventSystem.gameObject.SetActive(false);
                }
            }
        }
    }

    private async void HandleAuthenticationSucceeded(PlayFabManager.FinalPlayerDataResponse data)
    {
        RefreshProfile(data);
        Scene loginScene = SceneManager.GetSceneByName(LoginSceneName);
        if (loginScene.isLoaded)
        {
            AsyncOperation operation = SceneManager.UnloadSceneAsync(loginScene);
            if (operation != null)
            {
                while (!operation.isDone)
                {
                    await Task.Yield();
                }
            }
        }

        ShowMainMenu();
    }

    public void ShowMainMenu()
    {
        ShowOnly(mainMenuPanel);
        RefreshProfile(PlayFabManager.CurrentPlayerData);
    }

    public void StartRandomGame()
    {
        if (!RequireLogin(profileStatusText)) return;
        photonManager.CreateRandomGame();
    }

    public void QuickMatch()
    {
        if (!RequireLogin(profileStatusText)) return;
        photonManager.JoinQuickMatch();
    }

    public void ShowServerList()
    {
        if (!RequireLogin(profileStatusText)) return;
        ShowOnly(serverListPanel);
        if (noServersText != null)
        {
            noServersText.gameObject.SetActive(true);
            noServersText.text = "BUSCANDO SERVIDORES...";
        }
        photonManager.EnterServerBrowser();
    }

    public void ShowCreateMatch()
    {
        ShowOnly(createMatchPanel);
        SetMessage(createStatusText, string.Empty);
    }

    public void ShowJoinMatch()
    {
        ShowOnly(joinMatchPanel);
        SetMessage(joinStatusText, string.Empty);
    }

    public void CreateGame()
    {
        if (!RequireLogin(createStatusText)) return;
        int playerCount = playerCountDropdown != null ? playerCountDropdown.value + 2 : 2;
        SetMessage(createStatusText, "Creando partida...");
        photonManager.CreateNamedGame(
            createNameInput != null ? createNameInput.text : string.Empty,
            playerCount,
            privateToggle != null && privateToggle.isOn);
    }

    public void JoinGameByName()
    {
        if (!RequireLogin(joinStatusText)) return;
        SetMessage(joinStatusText, "Buscando partida...");
        photonManager.JoinNamedGame(joinNameInput != null ? joinNameInput.text : string.Empty);
    }

    public void ExitGame()
    {
        Application.Quit();
    }

    public void HideAll()
    {
        SetPanelActive(startPanel, false);
        SetPanelActive(mainMenuPanel, false);
        SetPanelActive(serverListPanel, false);
        SetPanelActive(createMatchPanel, false);
        SetPanelActive(joinMatchPanel, false);
    }

    private async void ChangeCharacterColor(int selectedIndex)
    {
        if (!PlayFabClientAPI.IsClientLoggedIn())
        {
            return;
        }

        string color = PlayFabManager.ColorFromIndex(selectedIndex);
        SetMessage(profileStatusText, "Guardando color por CloudScript...");
        try
        {
            await PlayFabManager.GuardarColorPersonajeAsync(color);
            SetMessage(profileStatusText, $"Color {color} guardado.");
        }
        catch (Exception exception)
        {
            Debug.LogException(exception);
            SetMessage(profileStatusText, $"Error al guardar el color: {exception.Message}");
        }
    }

    private void RefreshProfile(PlayFabManager.FinalPlayerDataResponse data)
    {
        if (data == null)
        {
            return;
        }

        if (profileText != null)
        {
            profileText.text =
                $"NIVEL  {data.nivel}\n\nKILLS TOTALES  {data.kills}\n\nMUERTES TOTALES  {data.muertes}\n\nCOLOR  {data.colorPersonaje}";
        }

        if (colorDropdown != null)
        {
            colorDropdown.SetValueWithoutNotify(PlayFabManager.ColorToIndex(data.colorPersonaje));
            colorDropdown.RefreshShownValue();
        }
    }

    private bool RequireLogin(TMP_Text status)
    {
        if (PlayFabClientAPI.IsClientLoggedIn())
        {
            return true;
        }

        SetMessage(status, "Debes iniciar sesión antes de jugar.");
        return false;
    }

    private void ShowOnly(GameObject selectedPanel)
    {
        SetPanelActive(startPanel, selectedPanel == startPanel);
        SetPanelActive(mainMenuPanel, selectedPanel == mainMenuPanel);
        SetPanelActive(serverListPanel, selectedPanel == serverListPanel);
        SetPanelActive(createMatchPanel, selectedPanel == createMatchPanel);
        SetPanelActive(joinMatchPanel, selectedPanel == joinMatchPanel);
    }

    private void RefreshServerList(List<SessionInfo> sessions)
    {
        foreach (GameObject row in generatedServerRows)
        {
            Destroy(row);
        }
        generatedServerRows.Clear();

        if (serverButtonTemplate == null || serverContent == null)
        {
            return;
        }

        foreach (SessionInfo session in sessions)
        {
            if (!session.IsVisible || !session.IsOpen || session.PlayerCount >= session.MaxPlayers)
            {
                continue;
            }

            Button row = Instantiate(serverButtonTemplate, serverContent);
            row.gameObject.SetActive(true);
            row.name = $"Servidor_{session.Name}";
            TMP_Text label = row.GetComponentInChildren<TMP_Text>();
            if (label != null)
            {
                label.text = $"{session.Name}     {session.PlayerCount}/{session.MaxPlayers}     UNIRSE";
            }

            string sessionName = session.Name;
            row.onClick.AddListener(() => photonManager.JoinNamedGame(sessionName));
            generatedServerRows.Add(row.gameObject);
        }

        bool empty = generatedServerRows.Count == 0;
        if (noServersText != null)
        {
            noServersText.gameObject.SetActive(empty);
            noServersText.text = "NO HAY PARTIDAS DISPONIBLES";
        }
        SetMessage(serverStatusText, empty ? "Puedes crear una partida nueva." : string.Empty);
    }

    private void ShowConnectionMessage(string message)
    {
        if (startPanel != null && startPanel.activeSelf)
        {
            SetMessage(startPromptText, message);
        }
        else if (joinMatchPanel != null && joinMatchPanel.activeSelf)
        {
            SetMessage(joinStatusText, message);
        }
        else if (createMatchPanel != null && createMatchPanel.activeSelf)
        {
            SetMessage(createStatusText, message);
        }
        else if (serverListPanel != null && serverListPanel.activeSelf)
        {
            SetMessage(serverStatusText, message);
        }
    }

    private static void SetPanelActive(GameObject panel, bool active)
    {
        if (panel != null) panel.SetActive(active);
    }

    private static void SetMessage(TMP_Text label, string message)
    {
        if (label == null) return;
        label.text = message;
        label.gameObject.SetActive(!string.IsNullOrEmpty(message));
    }
}
