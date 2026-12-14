using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Utilities;

public sealed class TitleSceneStart : MonoBehaviour
{
    [SerializeField] private string destinationScene = "Kubodera_Dev";

    private IDisposable buttonPressSubscription;

    private void OnEnable()
    {
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        buttonPressSubscription = InputSystem.onAnyButtonPress.Call(OnButtonPressed);
    }

    private void OnDisable()
    {
        buttonPressSubscription?.Dispose();
        buttonPressSubscription = null;
    }

    private void OnButtonPressed(InputControl control)
    {
        if (control.device is Keyboard || control.device is Gamepad || control.device is Joystick)
        {
            LoadDestination();
        }
    }

    public void LoadDestination()
    {
        FadeSceneTransition.Load(destinationScene);
    }
}
