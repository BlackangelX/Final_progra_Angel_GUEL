using System;
using System.Threading.Tasks;
using PlayFab;
using PlayFab.ClientModels;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public sealed class PlayFabLoginController : PlayFabManager
{
    public static event Action<FinalPlayerDataResponse> AuthenticationSucceeded;

    [Header("Configuración de PlayFab")]
    [Tooltip("ID del título creado en PlayFab Game Manager. También puede configurarse en PlayFabSharedSettings.")]
    [SerializeField] private string titleId;

    [Header("Navegación")]
    [Tooltip("Escena que se abrirá después de iniciar sesión correctamente.")]
    [SerializeField] private string nextSceneName = "SampleScene";
    [Tooltip("Debe permanecer apagado para realizar las tareas en la escena de login.")]
    [SerializeField] private bool loadNextSceneAfterLogin;

    [Header("Paneles")]
    [SerializeField] private GameObject loginPanel;
    [SerializeField] private GameObject createAccountPanel;

    [Header("Iniciar sesión")]
    [SerializeField] private TMP_InputField loginEmailInput;
    [SerializeField] private TMP_InputField loginPasswordInput;
    [SerializeField] private Button loginButton;
    [SerializeField] private TMP_Text loginStatusText;

    [Header("Crear cuenta")]
    [SerializeField] private TMP_InputField registerEmailInput;
    [SerializeField] private TMP_InputField registerUsernameInput;
    [SerializeField] private TMP_InputField registerPasswordInput;
    [SerializeField] private Button registerButton;
    [SerializeField] private TMP_Text registerStatusText;

    private bool requestInProgress;

    private void Awake()
    {
        if (!string.IsNullOrWhiteSpace(titleId))
        {
            PlayFabSettings.TitleId = titleId.Trim();
        }

        Canvas canvas = GetComponent<Canvas>();
        if (canvas != null)
        {
            canvas.overrideSorting = true;
            canvas.sortingOrder = 50;
        }

        ShowLoginPanel();
    }

    public void ShowLoginPanel()
    {
        loginPanel.SetActive(true);
        createAccountPanel.SetActive(false);
        SetStatus(loginStatusText, string.Empty, false);
    }

    public void ShowCreateAccountPanel()
    {
        loginPanel.SetActive(false);
        createAccountPanel.SetActive(true);
        SetStatus(registerStatusText, string.Empty, false);
    }

    public async void Login()
    {
        if (requestInProgress)
        {
            return;
        }

        string email = loginEmailInput.text.Trim();
        string password = loginPasswordInput.text;

        if (!ValidatePlayFabConfiguration(loginStatusText) ||
            !ValidateCredentials(email, password, loginStatusText))
        {
            return;
        }

        SetBusy(true);
        SetStatus(loginStatusText, "Iniciando sesión...", false);
        bool loginSuccessful = false;

        try
        {
            await LoginWithEmailAsync(email, password);
            Debug.Log("Inicio de sesión exitoso.");

            FinalPlayerDataResponse playerData = await CargarDatosFinalesAsync();

            SetStatus(
                loginStatusText,
                $"Sesión iniciada. Nivel {playerData.nivel}, " +
                $"{playerData.kills} kills, {playerData.muertes} muertes.",
                false);
            loginSuccessful = true;
            AuthenticationSucceeded?.Invoke(playerData);
        }
        catch (Exception exception)
        {
            Debug.LogException(exception);
            SetStatus(loginStatusText, $"Error: {exception.Message}", true);
        }
        finally
        {
            SetBusy(false);
        }

        if (!loginSuccessful)
        {
            return;
        }

        if (!loadNextSceneAfterLogin)
        {
            return;
        }

        await Task.Delay(500);

        if (!Application.CanStreamedLevelBeLoaded(nextSceneName))
        {
            const string message = "No se encontró la escena siguiente en Build Settings.";
            Debug.LogError($"{message}: {nextSceneName}");
            SetStatus(loginStatusText, message, true);
            return;
        }

        SceneManager.LoadScene(nextSceneName);
    }

    public async void CreateAccount()
    {
        if (requestInProgress)
        {
            return;
        }

        string email = registerEmailInput.text.Trim();
        string username = registerUsernameInput.text.Trim();
        string password = registerPasswordInput.text;

        if (!ValidatePlayFabConfiguration(registerStatusText) ||
            !ValidateRegistration(email, username, password))
        {
            return;
        }

        SetBusy(true);
        SetStatus(registerStatusText, "Creando cuenta...", false);

        try
        {
            await RegisterUserAsync(email, username, password);
            Debug.Log("Cuenta creada exitosamente.");
            SetStatus(registerStatusText, "Cuenta creada. Cargando tus datos...", false);

            FinalPlayerDataResponse playerData = await CargarDatosFinalesAsync();
            SetStatus(registerStatusText, "Cuenta creada. Entrando al menú...", false);
            AuthenticationSucceeded?.Invoke(playerData);
        }
        catch (Exception exception)
        {
            Debug.LogException(exception);
            SetStatus(registerStatusText, $"Error: {exception.Message}", true);
        }
        finally
        {
            SetBusy(false);
        }
    }

    private Task<LoginResult> LoginWithEmailAsync(string email, string password)
    {
        var completion = new TaskCompletionSource<LoginResult>(TaskCreationOptions.RunContinuationsAsynchronously);
        var request = new LoginWithEmailAddressRequest
        {
            Email = email,
            Password = password
        };

        PlayFabClientAPI.LoginWithEmailAddress(
            request,
            result => completion.TrySetResult(result),
            error => completion.TrySetException(new Exception(error.GenerateErrorReport())));

        return completion.Task;
    }

    private Task<RegisterPlayFabUserResult> RegisterUserAsync(string email, string username, string password)
    {
        var completion = new TaskCompletionSource<RegisterPlayFabUserResult>(TaskCreationOptions.RunContinuationsAsynchronously);
        var request = new RegisterPlayFabUserRequest
        {
            Email = email,
            Username = username,
            Password = password,
            RequireBothUsernameAndEmail = true
        };

        PlayFabClientAPI.RegisterPlayFabUser(
            request,
            result => completion.TrySetResult(result),
            error => completion.TrySetException(new Exception(error.GenerateErrorReport())));

        return completion.Task;
    }

    private bool ValidatePlayFabConfiguration(TMP_Text statusText)
    {
        if (!string.IsNullOrWhiteSpace(PlayFabSettings.TitleId))
        {
            return true;
        }

        const string message = "Configura el Title ID de PlayFab en el Inspector.";
        Debug.LogError(message);
        SetStatus(statusText, message, true);
        return false;
    }

    private bool ValidateCredentials(string email, string password, TMP_Text statusText)
    {
        if (!IsValidEmail(email))
        {
            SetStatus(statusText, "Escribe un correo válido.", true);
            return false;
        }

        if (password.Length < 6)
        {
            SetStatus(statusText, "La contraseña debe tener al menos 6 caracteres.", true);
            return false;
        }

        return true;
    }

    private bool ValidateRegistration(string email, string username, string password)
    {
        if (!IsValidEmail(email))
        {
            SetStatus(registerStatusText, "Escribe un correo válido.", true);
            return false;
        }

        if (username.Length < 3 || username.Length > 20)
        {
            SetStatus(registerStatusText, "El usuario debe tener entre 3 y 20 caracteres.", true);
            return false;
        }

        if (password.Length < 6)
        {
            SetStatus(registerStatusText, "La contraseña debe tener al menos 6 caracteres.", true);
            return false;
        }

        return true;
    }

    private void SetBusy(bool busy)
    {
        requestInProgress = busy;
        loginButton.interactable = !busy;
        registerButton.interactable = !busy;
    }

    private static bool IsValidEmail(string email)
    {
        return !string.IsNullOrWhiteSpace(email) && email.Contains("@") && email.Contains(".");
    }

    private static void SetStatus(TMP_Text label, string message, bool isError)
    {
        label.text = message;
        label.color = isError
            ? new Color(1f, 0.38f, 0.32f)
            : new Color(0.25f, 0.95f, 0.78f);
        label.gameObject.SetActive(!string.IsNullOrEmpty(message));
    }
}
