using UnityEngine;
using UnityEngine.SceneManagement;

public class MenuController : MonoBehaviour
{
    [SerializeField] private string _teleoperatorScene = "XR-Operator";
    [SerializeField] private string _arTeleoperatorScene = "AR-Operator";
    [SerializeField] private string _robotScene = "Robot";

    public void LoadTeleoperator() => SceneManager.LoadScene(_teleoperatorScene);

    public void LoadARTeleoperator() => SceneManager.LoadScene(_arTeleoperatorScene);

    public void LoadRobot() => SceneManager.LoadScene(_robotScene);
}
