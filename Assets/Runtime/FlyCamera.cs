using UnityEngine;
using UnityEngine.InputSystem;

public class FlyCamera : MonoBehaviour
{
    [SerializeField] private float _moveSpeed = 3f;
    [SerializeField] private float _boostMultiplier = 3f;
    [SerializeField] private float _lookSensitivity = 0.1f;
    [SerializeField] private bool _requireRightMouseToLook = true;

    [SerializeField] private Transform _focusTarget;
    [SerializeField] private Vector3 _focusOffset = new Vector3(0f, 1f, -3f);

    private float _yaw;
    private float _pitch;

    void Start()
    {
        var e = transform.eulerAngles;
        _yaw = e.y;
        _pitch = e.x;
    }

    void Update()
    {
        var keyboard = Keyboard.current;
        var mouse = Mouse.current;
        if (keyboard == null) return;

        if (_focusTarget != null && keyboard.fKey.wasPressedThisFrame)
        {
            FocusOnTarget();
        }

        if (mouse != null)
        {
            var look = !_requireRightMouseToLook || mouse.rightButton.isPressed;
            if (look)
            {
                var delta = mouse.delta.ReadValue();
                _yaw += delta.x * _lookSensitivity;
                _pitch -= delta.y * _lookSensitivity;
                _pitch = Mathf.Clamp(_pitch, -89f, 89f);
                transform.rotation = Quaternion.Euler(_pitch, _yaw, 0f);
            }
        }

        var move = Vector3.zero;
        if (keyboard.wKey.isPressed) move += Vector3.forward;
        if (keyboard.sKey.isPressed) move += Vector3.back;
        if (keyboard.aKey.isPressed) move += Vector3.left;
        if (keyboard.dKey.isPressed) move += Vector3.right;
        if (keyboard.eKey.isPressed) move += Vector3.up;
        if (keyboard.qKey.isPressed) move += Vector3.down;

        if (move == Vector3.zero) return;

        var speed = _moveSpeed;
        if (keyboard.leftShiftKey.isPressed) speed *= _boostMultiplier;

        transform.Translate(move.normalized * speed * Time.deltaTime, Space.Self);
    }

    private void FocusOnTarget()
    {
        transform.position = _focusTarget.position + _focusOffset;
        transform.LookAt(_focusTarget);
        var e = transform.eulerAngles;
        _yaw = e.y;
        _pitch = e.x > 180f ? e.x - 360f : e.x;
    }
}
