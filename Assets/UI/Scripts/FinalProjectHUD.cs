using System;
using System.Linq;
using System.Threading.Tasks;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public sealed class FinalProjectHUD : MonoBehaviour
{
    private PhotonManager photonManager;
    private TMP_Text scoreboardText;
    private TMP_Text healthText;
    private TMP_Text waitingText;
    private GameObject resultPanel;
    private TMP_Text resultTitle;
    private TMP_Text resultDetails;
    private bool resultSaved;
    private bool matchWasVisible;
    private bool connectionErrorVisible;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Install()
    {
        SceneManager.sceneLoaded -= HandleSceneLoaded;
        SceneManager.sceneLoaded += HandleSceneLoaded;
        TryCreate(SceneManager.GetActiveScene());
    }

    private static void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        TryCreate(scene);
    }

    private static void TryCreate(Scene scene)
    {
        if (scene.name != "SampleScene" || FindFirstObjectByType<FinalProjectHUD>() != null)
        {
            return;
        }

        GameObject root = new GameObject("Final Project HUD", typeof(RectTransform));
        SceneManager.MoveGameObjectToScene(root, scene);
        root.AddComponent<Canvas>();
        root.AddComponent<CanvasScaler>();
        root.AddComponent<GraphicRaycaster>();
        root.AddComponent<FinalProjectHUD>();
    }

    private void Awake()
    {
        Canvas canvas = GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.overrideSorting = true;
        canvas.sortingOrder = 80;

        CanvasScaler scaler = GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        BuildHud();
    }

    private void Start()
    {
        photonManager = FindFirstObjectByType<PhotonManager>();
        if (photonManager != null)
        {
            photonManager.ConnectionMessageChanged += HandleConnectionMessage;
        }
    }

    private void OnDestroy()
    {
        if (photonManager != null)
        {
            photonManager.ConnectionMessageChanged -= HandleConnectionMessage;
        }
    }

    private void Update()
    {
        if (photonManager == null)
        {
            photonManager = FindFirstObjectByType<PhotonManager>();
        }

        bool inMatch = photonManager != null && photonManager.IsInMatch;
        matchWasVisible |= inMatch;
        MovementController[] players = FindObjectsByType<MovementController>(FindObjectsSortMode.None)
            .Where(player => player.Object != null)
            .OrderBy(player => player.Object.InputAuthority.PlayerId)
            .ToArray();

        scoreboardText.gameObject.SetActive(inMatch);
        healthText.gameObject.SetActive(inMatch);
        waitingText.gameObject.SetActive(inMatch && players.Length < 2 && !connectionErrorVisible);

        if (!inMatch && !connectionErrorVisible)
        {
            resultPanel.SetActive(false);
            return;
        }

        if (inMatch)
        {
            UpdateScoreboard(players);
        }

        MovementController localPlayer = players.FirstOrDefault(player => player.Object.HasInputAuthority);
        if (localPlayer != null)
        {
            healthText.text = $"VIDA  {localPlayer.CurrentHealth}/{localPlayer.MaxHealth}";
        }

        MovementController finishedMatch = players.FirstOrDefault(player => player.MatchEnded);
        if (finishedMatch != null)
        {
            ShowResult(finishedMatch, localPlayer);
            if (!resultSaved && localPlayer != null)
            {
                resultSaved = true;
                SaveMatchResult(localPlayer.Kills, localPlayer.Deaths);
            }
        }
    }

    private void UpdateScoreboard(MovementController[] players)
    {
        int teamOneScore = players.Where(player => player.Team == 1).Sum(player => player.Kills);
        int teamTwoScore = players.Where(player => player.Team == 2).Sum(player => player.Kills);
        string rows = string.Join("\n", players.Select(player =>
            $"J{player.Object.InputAuthority.PlayerId}  EQ.{player.Team}     K {player.Kills}  /  M {player.Deaths}"));
        scoreboardText.text =
            $"MARCADOR  ·  EQUIPO 1: {teamOneScore}  |  EQUIPO 2: {teamTwoScore}\n" +
            (string.IsNullOrEmpty(rows) ? "Esperando jugadores..." : rows);
    }

    private void ShowResult(MovementController match, MovementController localPlayer)
    {
        resultPanel.SetActive(true);
        bool localWon = localPlayer != null && localPlayer.Team == match.WinningTeam;
        resultTitle.text = localWon ? "¡VICTORIA!" : "DERROTA";
        resultTitle.color = localWon
            ? new Color(0.22f, 1f, 0.62f)
            : new Color(1f, 0.28f, 0.22f);
        resultDetails.text =
            $"GANÓ EL EQUIPO {match.WinningTeam}\n" +
            $"PUNTO FINAL: JUGADOR {match.Winner.PlayerId}\n\n" +
            "El progreso de esta partida se guardará por CloudScript.";
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    private async void SaveMatchResult(int kills, int deaths)
    {
        try
        {
            await PlayFabManager.RegistrarResultadoPartidaAsync(kills, deaths);
            resultDetails.text += "\n\nPROGRESO GUARDADO CORRECTAMENTE";
        }
        catch (Exception exception)
        {
            Debug.LogException(exception);
            resultDetails.text += $"\n\nERROR AL GUARDAR: {exception.Message}";
        }
    }

    private void HandleConnectionMessage(string message)
    {
        if (!matchWasVisible || string.IsNullOrWhiteSpace(message))
        {
            return;
        }

        string lower = message.ToLowerInvariant();
        if (!lower.Contains("desconect") && !lower.Contains("host") && !lower.Contains("salió"))
        {
            return;
        }

        connectionErrorVisible = true;
        resultPanel.SetActive(true);
        resultTitle.text = "CONEXIÓN PERDIDA";
        resultTitle.color = new Color(1f, 0.3f, 0.2f);
        resultDetails.text = message + "\n\nRegresa al menú para buscar otra partida.";
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    private void BuildHud()
    {
        scoreboardText = CreateText(
            transform,
            "Scoreboard",
            new Vector2(25f, -25f),
            new Vector2(780f, 250f),
            26f,
            TextAlignmentOptions.TopLeft);
        RectTransform scoreboardRect = scoreboardText.rectTransform;
        scoreboardRect.anchorMin = scoreboardRect.anchorMax = new Vector2(0f, 1f);
        scoreboardRect.pivot = new Vector2(0f, 1f);

        healthText = CreateText(
            transform,
            "Health",
            new Vector2(25f, 25f),
            new Vector2(440f, 70f),
            28f,
            TextAlignmentOptions.MidlineLeft);
        RectTransform healthRect = healthText.rectTransform;
        healthRect.anchorMin = healthRect.anchorMax = new Vector2(0f, 0f);
        healthRect.pivot = new Vector2(0f, 0f);

        waitingText = CreateText(
            transform,
            "Waiting",
            Vector2.zero,
            new Vector2(920f, 160f),
            38f,
            TextAlignmentOptions.Center);
        waitingText.text = "ESPERANDO A OTRO JUGADOR...\nLa partida comenzará con un mínimo de 1 vs 1";

        resultPanel = CreatePanel(transform, "ResultPanel", Vector2.zero, new Vector2(900f, 650f));
        resultTitle = CreateText(resultPanel.transform, "ResultTitle", new Vector2(0f, 210f),
            new Vector2(780f, 100f), 58f, TextAlignmentOptions.Center);
        resultDetails = CreateText(resultPanel.transform, "ResultDetails", new Vector2(0f, 55f),
            new Vector2(760f, 220f), 25f, TextAlignmentOptions.Center);
        resultDetails.textWrappingMode = TextWrappingModes.Normal;

        Button menuButton = CreateButton(resultPanel.transform, "BackToMenu", "REGRESAR AL MENÚ",
            new Vector2(-195f, -205f));
        menuButton.onClick.AddListener(ReturnToMenu);
        Button exitButton = CreateButton(resultPanel.transform, "Exit", "SALIR DEL JUEGO",
            new Vector2(195f, -205f));
        exitButton.onClick.AddListener(() => Application.Quit());
        resultPanel.SetActive(false);
    }

    private void ReturnToMenu()
    {
        if (photonManager != null)
        {
            photonManager.ReturnToMainMenu();
        }
        else
        {
            MenuUIController.ResumeAuthenticatedSession = true;
            SceneManager.LoadScene("SampleScene");
        }
    }

    private static GameObject CreatePanel(Transform parent, string name, Vector2 position, Vector2 size)
    {
        GameObject panel = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Outline));
        panel.transform.SetParent(parent, false);
        SetRect(panel.GetComponent<RectTransform>(), position, size);
        panel.GetComponent<Image>().color = new Color(0.015f, 0.055f, 0.10f, 0.97f);
        Outline outline = panel.GetComponent<Outline>();
        outline.effectColor = new Color(0.12f, 0.82f, 1f, 0.9f);
        outline.effectDistance = new Vector2(3f, -3f);
        return panel;
    }

    private static TMP_Text CreateText(
        Transform parent,
        string name,
        Vector2 position,
        Vector2 size,
        float fontSize,
        TextAlignmentOptions alignment)
    {
        GameObject root = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        root.transform.SetParent(parent, false);
        SetRect(root.GetComponent<RectTransform>(), position, size);
        TMP_Text text = root.GetComponent<TMP_Text>();
        text.fontSize = fontSize;
        text.color = Color.white;
        text.fontStyle = FontStyles.Bold;
        text.alignment = alignment;
        text.raycastTarget = false;
        return text;
    }

    private static Button CreateButton(Transform parent, string name, string label, Vector2 position)
    {
        GameObject root = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button), typeof(Outline));
        root.transform.SetParent(parent, false);
        SetRect(root.GetComponent<RectTransform>(), position, new Vector2(330f, 75f));
        root.GetComponent<Image>().color = new Color(0.02f, 0.18f, 0.26f, 1f);
        Outline outline = root.GetComponent<Outline>();
        outline.effectColor = new Color(0.12f, 0.82f, 1f, 1f);
        outline.effectDistance = new Vector2(2f, -2f);
        TMP_Text text = CreateText(root.transform, "Label", Vector2.zero, new Vector2(310f, 65f), 21f,
            TextAlignmentOptions.Center);
        text.text = label;
        return root.GetComponent<Button>();
    }

    private static void SetRect(RectTransform rect, Vector2 position, Vector2 size)
    {
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
    }
}
