using UnityEngine;

public sealed class ResultTitleButton : MonoBehaviour
{
    [SerializeField] private string destinationScene = "Kubodera_Dev";

    private void Start()
    {
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    public void LoadDestination()
    {
        FadeSceneTransition.Load(destinationScene);
    }
}
