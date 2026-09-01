using UnityEngine;
using UnityEngine.SceneManagement;

public class MenuController : MonoBehaviour
{
    [SerializeField] private SceneReference _teleoperatorScene;
    [SerializeField] private SceneReference _robotScene;

    public void LoadTeleoperator() => SceneManager.LoadScene(_teleoperatorScene.SceneName);

    public void LoadRobot() => SceneManager.LoadScene(_robotScene.SceneName);
}
