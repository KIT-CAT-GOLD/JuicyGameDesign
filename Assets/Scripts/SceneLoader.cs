using UnityEngine;
using UnityEngine.SceneManagement;

[CreateAssetMenu(fileName = "SceneLoader", menuName = "Scriptable Objects/SceneLoader")]
public class SceneLoader : ScriptableObject
{
    public void ReloadScene()
    {
        Analytics.Instance?.EndSession("Reset", ()=> SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex)); 
    }
}
