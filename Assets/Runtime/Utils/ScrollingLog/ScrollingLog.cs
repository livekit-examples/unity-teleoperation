using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Runtime.Common
{
  // Simple scrolling window that prints to the application screen whatever is printed through
  // calls to the UnityEngine.Debug.Log method.
  [DefaultExecutionOrder(Int32.MinValue)]
  public class ScrollingLog: MonoBehaviour
  {
    /// Font size for log text entries. Spacing between log entries is also set to half this value.
    [SerializeField]
    private int LogEntryFontSize = 32;

    /// The maximum number of log entries to keep history of
    [SerializeField][Range(1, 100)]
    private int MaxLogCount = 100;

    /// Layout box containing the log entries
    [SerializeField]
    private VerticalLayoutGroup LogHistory = null;

    /// Log entry prefab used to generate new entries when requested
    [SerializeField]
    private TextMeshProUGUI LogEntryPrefab = null;

    [SerializeField]
    private Canvas Canvas = null;
    [SerializeField]
    private Renderer CurvedCanvasRenderer = null;

    /// Scroll view scrolled with the right controller thumbstick
    [SerializeField]
    private ScrollRect ScrollView = null;

    /// Scroll speed in normalized units per second
    [SerializeField]
    private float ScrollSpeed = 1.0f;

    /// Thumbstick dead zone below which no scrolling happens
    [SerializeField]
    private float ScrollDeadZone = 0.15f;

    private readonly List<TextMeshProUGUI> _logEntries = new List<TextMeshProUGUI>();

    private static ScrollingLog _instance;

    private void Awake()
    {
      _instance = this;
      LogHistory.spacing = LogEntryFontSize / 2f;
    }

    private void OnEnable()
    {
        // Using logMessageReceived (instead of logMessageReceivedThreaded) to ensure that
        // HandleDebugLog is only called from one thread (the main thread).
        Application.logMessageReceived += AddLogEntry;
    }

    private void OnDisable()
    {
        Application.logMessageReceived -= AddLogEntry;
    }

    private void OnDestroy()
    {
      _instance = null;
    }

    void Update()
    {
        bool toggle = OVRInput.GetDown(OVRInput.Button.One);

        // Keyboard equivalent for standalone/editor (new Input System).
        if (Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame)
            toggle = true;

        if (toggle)
        {
            Canvas.enabled = !Canvas.enabled;
            CurvedCanvasRenderer.enabled = !CurvedCanvasRenderer.enabled;
        }

        ScrollWithJoystick();
    }

    // Scrolls the scroll view vertically using the right controller thumbstick.
    private void ScrollWithJoystick()
    {
        if (ScrollView == null) return;

        float y = OVRInput.Get(OVRInput.Axis2D.PrimaryThumbstick, OVRInput.Controller.RTouch).y;

        // Keyboard equivalent for standalone/editor (new Input System).
        if (Keyboard.current != null)
        {
            if (Keyboard.current.upArrowKey.isPressed)   y += 1f;
            if (Keyboard.current.downArrowKey.isPressed) y -= 1f;
        }

        if (Mathf.Abs(y) < ScrollDeadZone) return;

        float pos = ScrollView.verticalNormalizedPosition + y * ScrollSpeed * Time.deltaTime;
        ScrollView.verticalNormalizedPosition = Mathf.Clamp01(pos);
    }

    // Creates a new log entry using the provided string.
    private void AddLogEntry(string str, string stackTrace, LogType type)
    {
      var newLogEntry = Instantiate(LogEntryPrefab, Vector3.zero, Quaternion.identity);
      newLogEntry.text = str;
      newLogEntry.fontSize = LogEntryFontSize;
      newLogEntry.color = Color.white;

      var transform = newLogEntry.transform;
      transform.SetParent(LogHistory.transform, false);
      transform.localScale = Vector3.one;

      _logEntries.Add(newLogEntry);

      if (_logEntries.Count > MaxLogCount)
      {
        var textObj = _logEntries.First();
        _logEntries.RemoveAt(0);
        Destroy(textObj.gameObject);
      }
    }

    public static void Clear()
    {
      if (_instance == null)
        return;

      foreach (var entry in _instance._logEntries)
        Destroy(entry.gameObject);

      _instance._logEntries.Clear();
    }
  }
}