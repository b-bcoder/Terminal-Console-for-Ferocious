using System;
using System.Collections.Generic;
using Il2CppInterop.Runtime.Injection;
using UnityEngine;

namespace FerociousConsole;

public sealed class ConsoleOverlay : MonoBehaviour
{
    private const string InputControlName = "FerociousConsoleInput";

    private readonly List<string> _output = new();
    private string _input = string.Empty;
    private bool _isOpen;
    private bool _stylesCreated;
    private bool _focusRequested;

    private float _previousTimeScale = 1f;
    private bool _previousCursorVisible = true;
    private CursorLockMode _previousCursorLockMode = CursorLockMode.None;

    private GUIStyle _titleStyle;
    private GUIStyle _statusStyle;
    private GUIStyle _bodyStyle;
    private GUIStyle _inputStyle;
    private GUIStyle _hintStyle;
    private GUIStyle _panelStyle;
    private GUIStyle _separatorStyle;

    static ConsoleOverlay()
    {
        ClassInjector.RegisterTypeInIl2Cpp<ConsoleOverlay>();
    }

    public ConsoleOverlay(IntPtr pointer)
        : base(pointer)
    {
    }

    private void Update()
    {
        if (Input.GetKeyDown(KeyCode.BackQuote))
        {
            Toggle();
        }
        else if (_isOpen && Input.GetKeyDown(KeyCode.Escape))
        {
            Close();
        }
    }

    private void Toggle()
    {
        if (_isOpen)
        {
            Close();
        }
        else
        {
            Open();
        }
    }

    private void Open()
    {
        if (_isOpen)
        {
            return;
        }

        _previousTimeScale = Time.timeScale;
        _previousCursorVisible = Cursor.visible;
        _previousCursorLockMode = Cursor.lockState;

        _isOpen = true;
        Time.timeScale = 0f;
        Cursor.visible = true;
        Cursor.lockState = CursorLockMode.None;

        if (_output.Count == 0)
        {
            _output.Add("Console initialized.");
            _output.Add("Type a command below...");
        }

        _focusRequested = true;
        ConsolePlugin.LoggerInstance?.LogInfo("Developer console opened.");
    }

    private void Close()
    {
        if (!_isOpen)
        {
            return;
        }

        _isOpen = false;
        Time.timeScale = _previousTimeScale;
        Cursor.visible = _previousCursorVisible;
        Cursor.lockState = _previousCursorLockMode;
        GUI.FocusControl(string.Empty);

        ConsolePlugin.LoggerInstance?.LogInfo("Developer console closed.");
    }

    private void OnDestroy()
    {
        if (_isOpen)
        {
            Close();
        }
    }

    private void OnGUI()
    {
        if (!_isOpen)
        {
            return;
        }

        CreateStyles();

        if (Event.current.type == EventType.KeyDown)
        {
            if (Event.current.keyCode == KeyCode.Return || Event.current.keyCode == KeyCode.KeypadEnter)
            {
                SubmitInput();
                Event.current.Use();
            }
        }

        float panelHeight = Mathf.Clamp(Screen.height * 0.56f, 330f, 560f);
        Rect panelRect = new Rect(0f, 0f, Screen.width, panelHeight);
        GUI.DrawTexture(panelRect, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 1f, new Color(0.035f, 0.035f, 0.055f, 0.94f), 0f, 0f);
        GUI.Box(panelRect, GUIContent.none, _panelStyle);

        float margin = Mathf.Clamp(Screen.width * 0.018f, 18f, 30f);
        float top = 22f;

        Rect titleRect = new Rect(margin, top, panelRect.width - margin * 2f - 100f, 38f);
        GUI.Label(titleRect, "FEROCIOUS DEVELOPER CONSOLE", _titleStyle);

        Rect statusRect = new Rect(panelRect.width - margin - 82f, top + 3f, 82f, 34f);
        GUI.Label(statusRect, "OPEN", _statusStyle);

        Rect separatorRect = new Rect(margin, top + 51f, panelRect.width - margin * 2f, 2f);
        GUI.Box(separatorRect, GUIContent.none, _separatorStyle);

        float outputTop = top + 76f;
        float inputHeight = 72f;
        float hintHeight = 34f;
        float outputHeight = Mathf.Max(70f, panelRect.height - outputTop - inputHeight - hintHeight - 18f);
        Rect outputRect = new Rect(margin, outputTop, panelRect.width - margin * 2f, outputHeight);

        foreach (string line in _output)
        {
            if (outputRect.height <= 0f)
            {
                break;
            }
        }

        float y = outputRect.y;
        foreach (string line in _output)
        {
            Rect lineRect = new Rect(outputRect.x, y, outputRect.width, 30f);
            GUI.Label(lineRect, line, _bodyStyle);
            y += 34f;
        }

        Rect inputRect = new Rect(margin, panelRect.height - inputHeight - hintHeight - 12f, panelRect.width - margin * 2f, inputHeight);
        GUI.SetNextControlName(InputControlName);
        _input = GUI.TextField(inputRect, _input, _inputStyle);

        Rect promptRect = new Rect(inputRect.x + 10f, inputRect.y + 19f, 34f, 34f);
        GUI.Label(promptRect, ">_", _bodyStyle);

        Rect hintRect = new Rect(margin, panelRect.height - hintHeight - 2f, panelRect.width - margin * 2f, hintHeight);
        GUI.Label(hintRect, "Press ~ or ESC to close", _hintStyle);

        if (_focusRequested)
        {
            GUI.FocusControl(InputControlName);
            _focusRequested = false;
        }
    }

    private void SubmitInput()
    {
        string command = _input.Trim();
        if (command.Length == 0)
        {
            return;
        }

        _output.Add("> " + command);
        _output.Add("Command parser not available in this phase.");
        _input = string.Empty;
    }

    private void CreateStyles()
    {
        if (_stylesCreated)
        {
            return;
        }

        _titleStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = Mathf.Clamp((int)(Screen.width * 0.017f), 20, 28),
            fontStyle = FontStyle.Bold,
            normal = { textColor = new Color(0.94f, 0.94f, 1f) }
        };

        _statusStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 18,
            alignment = TextAnchor.UpperRight,
            normal = { textColor = new Color(0.05f, 1f, 0.30f) }
        };

        _bodyStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 17,
            richText = false,
            normal = { textColor = new Color(0.58f, 0.62f, 1f) }
        };

        _inputStyle = new GUIStyle(GUI.skin.textField)
        {
            fontSize = 20,
            padding = new RectOffset(52, 12, 22, 12),
            alignment = TextAnchor.MiddleLeft,
            normal =
            {
                textColor = new Color(0.93f, 0.93f, 0.93f),
                background = Texture2D.grayTexture
            },
            focused =
            {
                textColor = new Color(0.93f, 0.93f, 0.93f),
                background = Texture2D.grayTexture
            }
        };

        _hintStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 15,
            normal = { textColor = new Color(0.72f, 0.72f, 0.82f) }
        };

        _panelStyle = new GUIStyle(GUI.skin.box)
        {
            normal = { background = Texture2D.whiteTexture, textColor = Color.clear }
        };

        _separatorStyle = new GUIStyle(GUI.skin.box)
        {
            normal = { background = Texture2D.whiteTexture }
        };

        _stylesCreated = true;
    }
}
