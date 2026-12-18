using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Screen = UnityEngine.Device.Screen;

public sealed class AuthenticationScreen : MonoBehaviour
{
    private const string AuthenticationScenePath = "Assets/Scenes/Authentication Scene.unity";
    private const string MainMenuScenePath = "Assets/Scenes/Main Menu.unity";
    private const string LocalPlayPreference = "GemStoneHorizon.LocalPlaySelected";

    private static bool openCloudOnLoad;

    [SerializeField] private RectTransform safeContent;
    [SerializeField] private GameObject welcomePanel;
    [SerializeField] private GameObject consentPanel;
    [SerializeField] private GameObject providerPanel;
    [SerializeField] private GameObject profilePanel;
    [SerializeField] private GameObject localPanel;
    [SerializeField] private TMP_Text localStatus;
    [SerializeField] private Button localBackButton;
    [SerializeField] private Button consentBackButton;
    [SerializeField] private TMP_Text providerStatus;
    [SerializeField] private TMP_Text profileStatus;
    [SerializeField] private Toggle cloudAgreement;
    [SerializeField] private Button continueButton;
    [SerializeField] private Button profilePreviewButton;
    [SerializeField] private Button profileContinueButton;
    [SerializeField] private TMP_InputField displayName;

    private Rect previousSafeArea;
    private Vector2Int previousScreenSize;
    private bool openedFromMenu;
    private bool loadingMenu;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetCloudRequest()
    {
        openCloudOnLoad = false;
    }

    private void OnEnable()
    {
        previousScreenSize = default;
        ApplySafeArea();
    }

    private void Start()
    {
        openedFromMenu = openCloudOnLoad;
        openCloudOnLoad = false;

        if (openedFromMenu)
        {
            ShowCloudSetup();
        }
        else if (PlayerPrefs.GetInt(LocalPlayPreference, 0) == 1)
        {
            LoadMainMenu(rememberChoice: false);
        }
        else
        {
            ShowWelcome();
        }
    }

    private void Update()
    {
        ApplySafeArea();
    }

    public void ShowWelcome()
    {
        SetPanel(welcomePanel);
    }

    public void ShowLocalPlay()
    {
        LoadMainMenu(rememberChoice: true);
    }

    public static void OpenCloudSetupFromMenu()
    {
        if (openCloudOnLoad)
        {
            return;
        }

        int sceneIndex = SceneUtility.GetBuildIndexByScenePath(AuthenticationScenePath);
        if (sceneIndex < 0)
        {
            Debug.LogError("Authentication Scene is missing from the active build profile.");
            return;
        }

        openCloudOnLoad = true;
        SceneManager.LoadSceneAsync(sceneIndex);
    }

    public void ShowCloudSetup()
    {
        cloudAgreement.SetIsOnWithoutNotify(false);
        SetCloudAgreement(false);
        consentBackButton.gameObject.SetActive(openedFromMenu);
        SetPanel(consentPanel);
    }

    public void ReturnToMenu()
    {
        LoadMainMenu(rememberChoice: false);
    }

    public void SetCloudAgreement(bool accepted)
    {
        continueButton.interactable = accepted;
    }

    public void ShowProviders()
    {
        if (cloudAgreement.isOn)
        {
            providerStatus.text = string.Empty;
            profilePreviewButton.interactable = false;
            SetPanel(providerPanel);
        }
    }

    public void PreviewProvider(string providerName)
    {
        if (cloudAgreement.isOn)
        {
            providerStatus.text = $"{providerName} sign-in is pending setup.";
            profilePreviewButton.interactable = true;
        }
    }

    public void ShowProfilePreview()
    {
        if (cloudAgreement.isOn && profilePreviewButton.interactable)
        {
            SetPanel(profilePanel);
            UpdateDisplayName(displayName.text);
        }
    }

    public void UpdateDisplayName(string value)
    {
        profileContinueButton.interactable = !string.IsNullOrWhiteSpace(value);
        profileStatus.text = string.Empty;
    }

    public void PreviewProfile()
    {
        if (!string.IsNullOrWhiteSpace(displayName.text))
        {
            profileStatus.text = "Profile preview complete. Entries are not saved.";
        }
    }

    private void SetPanel(GameObject activePanel)
    {
        welcomePanel.SetActive(activePanel == welcomePanel);
        consentPanel.SetActive(activePanel == consentPanel);
        providerPanel.SetActive(activePanel == providerPanel);
        profilePanel.SetActive(activePanel == profilePanel);
        localPanel.SetActive(activePanel == localPanel);
    }

    private void LoadMainMenu(bool rememberChoice)
    {
        if (loadingMenu)
        {
            return;
        }

        SetPanel(localPanel);
        int sceneIndex = SceneUtility.GetBuildIndexByScenePath(MainMenuScenePath);
        if (sceneIndex < 0)
        {
            localStatus.text = "Main Menu is missing from the active build profile.";
            localBackButton.gameObject.SetActive(true);
            return;
        }

        if (rememberChoice)
        {
            PlayerPrefs.SetInt(LocalPlayPreference, 1);
            PlayerPrefs.Save();
        }

        loadingMenu = true;
        localStatus.text = "Opening Main Menu…";
        localBackButton.gameObject.SetActive(false);
        SceneManager.LoadSceneAsync(sceneIndex);
    }

    private void ApplySafeArea()
    {
        var screenSize = new Vector2Int(Screen.width, Screen.height);
        Rect safeArea = Screen.safeArea;
        if (screenSize.x == 0 || screenSize.y == 0 || (screenSize == previousScreenSize && safeArea == previousSafeArea))
        {
            return;
        }

        previousScreenSize = screenSize;
        previousSafeArea = safeArea;

        float horizontalInset = Mathf.Max(safeArea.width * 0.075f, (safeArea.width - safeArea.height * 0.56f) * 0.5f);
        safeContent.anchorMin = new Vector2((safeArea.xMin + horizontalInset) / screenSize.x, safeArea.yMin / screenSize.y);
        safeContent.anchorMax = new Vector2((safeArea.xMax - horizontalInset) / screenSize.x, safeArea.yMax / screenSize.y);
    }
}
