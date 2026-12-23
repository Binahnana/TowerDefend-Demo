using UnityEngine;
using UnityEngine.SceneManagement;

public class Menu : MonoBehaviour
{
    public void OnStart()
    {
        SceneManager.LoadScene("SampleScene");
    }
    public void OnExit()
    {
        Application.Quit();
    }
}