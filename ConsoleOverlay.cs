using System;
using System.Collections.Generic;
using BSS.Utilities;
using Il2CppInterop.Runtime.Injection;
using UnityEngine;
using UnityEngine.AI;

namespace FerociousConsole;

public sealed class ConsoleOverlay : MonoBehaviour
{
    private const string InputControlName = "FerociousConsoleInput";

    private readonly List<string> _output = new();
    private string _input = string.Empty;
    private bool _isOpen;
    private bool _stylesCreated;
    private bool _focusRequested;
    private bool _ownExistingPause;
    private bool _previousPhysicsAutoSimulation;
    private float _previousFixedDeltaTime;
    private readonly List<AnimatorPauseState> _animators = new();
    private readonly List<RigidbodyPauseState> _rigidbodies = new();
    private readonly List<ParticlePauseState> _particles = new();
    private readonly List<NavMeshAgentPauseState> _navMeshAgents = new();

    private sealed class AnimatorPauseState
    {
        public Animator Animator;
        public float Speed;
        public AnimatorUpdateMode UpdateMode;
        public bool Enabled;
    }

    private sealed class RigidbodyPauseState
    {
        public Rigidbody Rigidbody;
        public bool IsKinematic;
        public RigidbodyConstraints Constraints;
        public Vector3 Velocity;
        public Vector3 AngularVelocity;
    }

    private sealed class ParticlePauseState
    {
        public ParticleSystem ParticleSystem;
        public bool WasPlaying;
    }

    private sealed class NavMeshAgentPauseState
    {
        public NavMeshAgent Agent;
        public bool IsStopped;
        public Vector3 Velocity;
    }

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

        if (_isOpen)
        {
            Cursor.visible = true;
            Cursor.lockState = CursorLockMode.None;
        }
    }

    private void LateUpdate()
    {
        if (_isOpen)
        {
            Cursor.visible = true;
            Cursor.lockState = CursorLockMode.None;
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
        PauseWorld();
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
        ResumeWorld();
        Time.timeScale = _previousTimeScale;
        Cursor.visible = _previousCursorVisible;
        Cursor.lockState = _previousCursorLockMode;
        GUI.FocusControl(string.Empty);

        ConsolePlugin.LoggerInstance?.LogInfo("Developer console closed.");
    }

    private void PauseWorld()
    {
        _previousFixedDeltaTime = Time.fixedDeltaTime;
        _previousPhysicsAutoSimulation = Physics.autoSimulation;

        try
        {
            if (!InGameMenuPauseOverride.InGameTimePaused)
            {
                InGameMenuPauseOverride.PauseInGameTimeAndAudio();
                _ownExistingPause = true;
            }
            else
            {
                _ownExistingPause = false;
            }
        }
        catch (Exception ex)
        {
            ConsolePlugin.LoggerInstance?.LogWarning("Existing game pause API unavailable: " + ex.Message);
            _ownExistingPause = false;
        }

        Time.timeScale = 0f;
        Physics.autoSimulation = false;

        _animators.Clear();
        foreach (Animator animator in UnityEngine.Object.FindObjectsOfType<Animator>())
        {
            if (animator == null)
            {
                continue;
            }

            AnimatorPauseState state = new AnimatorPauseState
            {
                Animator = animator,
                Speed = animator.speed,
                UpdateMode = animator.updateMode,
                Enabled = animator.enabled
            };
            _animators.Add(state);
            animator.speed = 0f;
        }

        _rigidbodies.Clear();
        foreach (Rigidbody rigidbody in UnityEngine.Object.FindObjectsOfType<Rigidbody>())
        {
            if (rigidbody == null)
            {
                continue;
            }

            RigidbodyPauseState state = new RigidbodyPauseState
            {
                Rigidbody = rigidbody,
                IsKinematic = rigidbody.isKinematic,
                Constraints = rigidbody.constraints,
                Velocity = rigidbody.velocity,
                AngularVelocity = rigidbody.angularVelocity
            };
            _rigidbodies.Add(state);
            rigidbody.isKinematic = true;
            rigidbody.Sleep();
        }

        _particles.Clear();
        foreach (ParticleSystem particleSystem in UnityEngine.Object.FindObjectsOfType<ParticleSystem>())
        {
            if (particleSystem == null)
            {
                continue;
            }

            ParticlePauseState state = new ParticlePauseState
            {
                ParticleSystem = particleSystem,
                WasPlaying = particleSystem.isPlaying
            };
            _particles.Add(state);
            particleSystem.Pause(true);
        }

        _navMeshAgents.Clear();
        foreach (NavMeshAgent agent in UnityEngine.Object.FindObjectsOfType<NavMeshAgent>())
        {
            if (agent == null)
            {
                continue;
            }

            NavMeshAgentPauseState state = new NavMeshAgentPauseState
            {
                Agent = agent,
                IsStopped = agent.isStopped,
                Velocity = agent.velocity
            };
            _navMeshAgents.Add(state);
            agent.ResetPath();
            agent.isStopped = true;
            agent.velocity = Vector3.zero;
        }
    }

    private void ResumeWorld()
    {
        foreach (NavMeshAgentPauseState state in _navMeshAgents)
        {
            if (state.Agent == null)
            {
                continue;
            }

            state.Agent.isStopped = state.IsStopped;
            state.Agent.velocity = state.Velocity;
        }
        _navMeshAgents.Clear();

        foreach (ParticlePauseState state in _particles)
        {
            if (state.ParticleSystem == null)
            {
                continue;
            }

            if (state.WasPlaying)
            {
                state.ParticleSystem.Play(true);
            }
            else
            {
                state.ParticleSystem.Pause(true);
            }
        }
        _particles.Clear();

        foreach (RigidbodyPauseState state in _rigidbodies)
        {
            if (state.Rigidbody == null)
            {
                continue;
            }

            state.Rigidbody.isKinematic = state.IsKinematic;
            state.Rigidbody.constraints = state.Constraints;
            state.Rigidbody.velocity = state.Velocity;
            state.Rigidbody.angularVelocity = state.AngularVelocity;
            if (!state.IsKinematic)
            {
                state.Rigidbody.WakeUp();
            }
        }
        _rigidbodies.Clear();

        foreach (AnimatorPauseState state in _animators)
        {
            if (state.Animator == null)
            {
                continue;
            }

            state.Animator.speed = state.Speed;
            state.Animator.updateMode = state.UpdateMode;
            state.Animator.enabled = state.Enabled;
        }
        _animators.Clear();

        Physics.autoSimulation = _previousPhysicsAutoSimulation;
        Time.fixedDeltaTime = _previousFixedDeltaTime;

        if (_ownExistingPause)
        {
            try
            {
                InGameMenuPauseOverride.ResumeInGameTimeAndAudio();
            }
            catch (Exception ex)
            {
                ConsolePlugin.LoggerInstance?.LogWarning("Existing game resume API unavailable: " + ex.Message);
            }
            _ownExistingPause = false;
        }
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

        float panelHeight = Mathf.Clamp(Screen.height * 0.40f, 300f, 420f);
        Rect panelRect = new Rect(0f, Screen.height - panelHeight, Screen.width, panelHeight);
        GUI.DrawTexture(panelRect, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 1f, new Color(0f, 0f, 0f, 0.20f), 0f, 0f);
        GUI.Box(panelRect, GUIContent.none, _panelStyle);

        float margin = Mathf.Clamp(Screen.width * 0.018f, 18f, 30f);
        float top = panelRect.y + 22f;

        Rect titleRect = new Rect(margin, top, panelRect.width - margin * 2f - 100f, 38f);
        GUI.Label(titleRect, "FEROCIOUS DEVELOPER CONSOLE", _titleStyle);

        Rect statusRect = new Rect(panelRect.width - margin - 82f, top + 3f, 82f, 34f);
        GUI.Label(statusRect, "OPEN", _statusStyle);

        Rect separatorRect = new Rect(margin, top + 51f, panelRect.width - margin * 2f, 2f);
        GUI.Box(separatorRect, GUIContent.none, _separatorStyle);

        float outputTop = top + 76f;
        float inputHeight = 72f;
        float hintHeight = 34f;
        float outputHeight = Mathf.Max(70f, panelRect.y + panelRect.height - outputTop - inputHeight - hintHeight - 18f);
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

        Rect inputRect = new Rect(margin, panelRect.y + panelRect.height - inputHeight - hintHeight - 12f, panelRect.width - margin * 2f, inputHeight);
        GUI.SetNextControlName(InputControlName);
        _input = GUI.TextField(inputRect, _input, _inputStyle);

        Rect promptRect = new Rect(inputRect.x + 10f, inputRect.y + 19f, 34f, 34f);
        GUI.Label(promptRect, ">_", _bodyStyle);

        Rect hintRect = new Rect(margin, panelRect.y + panelRect.height - hintHeight - 2f, panelRect.width - margin * 2f, hintHeight);
        GUI.Label(hintRect, "Press ~ to close", _hintStyle);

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

        Texture2D inputBackground = MakeTexture(new Color(0.045f, 0.045f, 0.065f, 1f));
        Texture2D panelBackground = MakeTexture(new Color(0f, 0f, 0f, 0.20f));
        Texture2D separatorBackground = MakeTexture(new Color(0.42f, 0.42f, 0.50f, 0.75f));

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
                background = inputBackground
            },
            focused =
            {
                textColor = new Color(0.93f, 0.93f, 0.93f),
                background = inputBackground
            }
        };

        _hintStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 15,
            normal = { textColor = new Color(0.72f, 0.72f, 0.82f) }
        };

        _panelStyle = new GUIStyle(GUI.skin.box)
        {
            normal = { background = panelBackground, textColor = Color.clear }
        };

        _separatorStyle = new GUIStyle(GUI.skin.box)
        {
            normal = { background = separatorBackground }
        };

        _stylesCreated = true;
    }

    private static Texture2D MakeTexture(Color color)
    {
        Texture2D texture = new Texture2D(1, 1, TextureFormat.RGBA32, false);
        texture.SetPixel(0, 0, color);
        texture.Apply();
        return texture;
    }
}
