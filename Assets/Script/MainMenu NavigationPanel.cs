using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

public class MainMenuNavigationPanel : MonoBehaviour
{
    private const string MainMenuPath = "Assets/Scenes/Main Menu.unity";
    private const string MapPath = "Assets/Scenes/Map.unity";
    [SerializeField] private GameObject[] Panels;
    
    private Dictionary<string, GameObject> PanelsDictionary = new Dictionary<string, GameObject>();


    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        Initialise();
        OpenPanel("Menu Panel");
    }

    void Initialise()
    {
        foreach (var panel in Panels)
        {
            PanelsDictionary[panel.name] = panel;
        }
    }

    // Update is called once per frame
    void Update()
    {
        
    }

    public void OpenAccount()
    {
        OpenPanel("Account Panel");

    }

    public void CloseAccount()
    {
        OpenPanel("Menu Panel");
    }

    public void OpenCloudSetup()
    {
        AuthenticationScreen.OpenCloudSetupFromMenu();
    }

    public void OpenMap()
    {
        LoadScene(MapPath);
    }

    public static void OpenMainMenu() => LoadScene(MainMenuPath);

    private static void LoadScene(string path)
    {
        int sceneIndex = SceneUtility.GetBuildIndexByScenePath(path);
        if (sceneIndex >= 0)
        {
            SceneManager.LoadSceneAsync(sceneIndex);
        }
        else
        {
            Debug.LogError($"Scene is missing from the active build profile: {path}");
        }
    }

    private void OpenPanel(string panelName)
    {
        // iterate through every panel
       foreach(var panel in PanelsDictionary)
       {
            if(panel.Key == panelName)
            {
                panel.Value.SetActive(true);
            }
            else
            {
                panel.Value.SetActive(false);
            }

       }

    }

}
