using System;
using System.Collections.Generic;
using BSS.Utilities;
using Il2CppInterop.Runtime.Injection;
using CreatureMaster;
using UnityEngine;
using UnityEngine.AI;
using UI;
using VirtualTactician;

namespace FerociousConsole;

public sealed class ConsoleOverlay : MonoBehaviour
{
    private const string InputControlName = "FerociousConsoleInput";

    private readonly List<string> _output = new();
    private string _input = string.Empty;
    private bool _isOpen;
    private bool _hasInitializedOutput;
    private bool _stylesCreated;
    private bool _focusRequested;
    private bool _ownExistingPause;
    private bool _mouseLookLockCursor;
    private bool _mouseLookLockBodyRotation;
    private bool _cameraCaptured;
    private float _previousLookSensitivity;
    private bool _controlsCaptured;
    private bool _playerActionsWereEnabled;
    private bool _inventoryActionsWereEnabled;
    private bool _drivingActionsWereEnabled;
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
    private Texture2D _cursorTexture;
    private GameObject _selectedTarget;
    private string _selectedTargetName = string.Empty;
    private GameObject _pendingDelete;
    private string _pendingDeleteName = string.Empty;
    private GameObject _deleteToConfirm;
    private string _deleteToConfirmName = string.Empty;
    private bool _isDeleteAwaitingConfirmation;
    private Vector2 _cursorGuiPosition;
    private bool _cursorRequested;
    private const string CursorRequestor = "FerociousDeveloperConsole";
    private float _nextTameableScan;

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
        _cursorGuiPosition = new Vector2(Input.mousePosition.x, Screen.height - Input.mousePosition.y);

        if (Time.unscaledTime >= _nextTameableScan)
        {
            EnableDefaultEnemiesTameable();
            _nextTameableScan = Time.unscaledTime + 1f;
        }

        if (Input.GetKeyDown(KeyCode.BackQuote))
        {
            Toggle();
        }

        if (_isOpen)
        {
            ApplyCursorForTerminal();
            if (Input.GetMouseButtonDown(0))
            {
                SelectObjectUnderMouse();
            }
        }

        if (_isDeleteAwaitingConfirmation)
        {
            if (_deleteToConfirm == null)
            {
                _output.Add("Deleted: " + _deleteToConfirmName);
            }
            else
            {
                _output.Add("Deletion failed: " + _deleteToConfirmName + " is still present.");
            }

            _deleteToConfirm = null;
            _deleteToConfirmName = string.Empty;
            _isDeleteAwaitingConfirmation = false;
        }

        if (_pendingDelete != null)
        {
            GameObject pending = _pendingDelete;
            string name = _pendingDeleteName;
            _pendingDelete = null;
            _pendingDeleteName = string.Empty;

            try
            {
                UnityEngine.Object.Destroy(pending);
                _deleteToConfirm = pending;
                _deleteToConfirmName = name;
                _isDeleteAwaitingConfirmation = true;
            }
            catch (Exception ex)
            {
                _output.Add("Deletion failed: " + ex.Message);
            }
        }
    }

    private void LateUpdate()
    {
        if (_isOpen)
        {
            ApplyCursorForTerminal();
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
        DisableCameraInput();
        DisableGameplayControls();
        ApplyCursorForTerminal();

        if (!_hasInitializedOutput)
        {
            _output.Add("Console initialized.");
            _output.Add("Type a command below...");
            _hasInitializedOutput = true;
        }

        _focusRequested = true;
        ConsolePlugin.LoggerInstance?.LogInfo("Developer console opened.");
    }

    private void DisableCameraInput()
    {
        _cameraCaptured = false;
        _previousLookSensitivity = PlayerController.debug_lookSensitivity;

        try
        {
            PlayerController player = PlayerController.Instance;
            if (player != null)
            {
                MouseLook mouseLook = player.MouseLook;
                if (mouseLook != null)
                {
                    _mouseLookLockCursor = mouseLook.lockCursor;
                    _mouseLookLockBodyRotation = mouseLook.lockBodyRotation;
                    mouseLook.lockCursor = false;
                    mouseLook.lockBodyRotation = true;
                    _cameraCaptured = true;
                }
            }

            PlayerController.Player_SetSensitivity(0f);
        }
        catch (Exception ex)
        {
            ConsolePlugin.LoggerInstance?.LogWarning("Unable to disable camera input: " + ex.Message);
        }
    }

    private void RestoreCameraInput()
    {
        if (_cameraCaptured)
        {
            try
            {
                PlayerController player = PlayerController.Instance;
                if (player != null)
                {
                    MouseLook mouseLook = player.MouseLook;
                    if (mouseLook != null)
                    {
                        mouseLook.lockCursor = _mouseLookLockCursor;
                        mouseLook.lockBodyRotation = _mouseLookLockBodyRotation;
                    }
                }
            }
            catch (Exception ex)
            {
                ConsolePlugin.LoggerInstance?.LogWarning("Unable to restore camera input: " + ex.Message);
            }
        }

        try
        {
            PlayerController.Player_SetSensitivity(_previousLookSensitivity);
        }
        catch (Exception ex)
        {
            ConsolePlugin.LoggerInstance?.LogWarning("Unable to restore camera sensitivity: " + ex.Message);
        }

        _cameraCaptured = false;
    }

    private void ApplyCursorForTerminal()
    {
        try
        {
            Cursor.SetCursor(null, Vector2.zero, CursorMode.Auto);
        }
        catch
        {
        }

        Cursor.visible = true;
        Cursor.lockState = CursorLockMode.None;
        RequestGameCursor();
    }

    private void RequestGameCursor()
    {
        try
        {
            CursorController controller = CursorController.Instance;
            if (controller != null)
            {
                controller.RequestCursor(CursorRequestor);
                _cursorRequested = true;
            }
        }
        catch (Exception ex)
        {
            ConsolePlugin.LoggerInstance?.LogWarning("Unable to request game cursor: " + ex.Message);
        }
    }

    private void ReleaseCursorRequest()
    {
        if (!_cursorRequested)
        {
            return;
        }

        try
        {
            CursorController controller = CursorController.Instance;
            if (controller != null)
            {
                controller.ReleaseCursor(CursorRequestor);
            }
        }
        catch (Exception ex)
        {
            ConsolePlugin.LoggerInstance?.LogWarning("Unable to release game cursor: " + ex.Message);
        }
        finally
        {
            _cursorRequested = false;
        }
    }

    private void DisableGameplayControls()
    {
        _controlsCaptured = false;

        try
        {
            PlayerControlsInfo controlsInfo = PlayerControlsInfo.Instance;
            if (controlsInfo == null)
            {
                return;
            }

            PlayerControls controls = controlsInfo.Controls;
            if (controls == null)
            {
                return;
            }

            _playerActionsWereEnabled = controls.Player.enabled;
            _inventoryActionsWereEnabled = controls.Inventory.enabled;
            _drivingActionsWereEnabled = controls.Driving.enabled;

            controls.Player.Disable();
            controls.Inventory.Disable();
            controls.Driving.Disable();
            _controlsCaptured = true;
        }
        catch (Exception ex)
        {
            ConsolePlugin.LoggerInstance?.LogWarning("Unable to disable gameplay keybinds: " + ex.Message);
        }
    }

    private void RestoreGameplayControls()
    {
        if (!_controlsCaptured)
        {
            return;
        }

        try
        {
            PlayerControlsInfo controlsInfo = PlayerControlsInfo.Instance;
            if (controlsInfo == null)
            {
                return;
            }

            PlayerControls controls = controlsInfo.Controls;
            if (controls == null)
            {
                return;
            }

            if (_playerActionsWereEnabled)
            {
                controls.Player.Enable();
            }
            if (_inventoryActionsWereEnabled)
            {
                controls.Inventory.Enable();
            }
            if (_drivingActionsWereEnabled)
            {
                controls.Driving.Enable();
            }
        }
        catch (Exception ex)
        {
            ConsolePlugin.LoggerInstance?.LogWarning("Unable to restore gameplay keybinds: " + ex.Message);
        }
        finally
        {
            _controlsCaptured = false;
        }
    }

    private void Close()
    {
        if (!_isOpen)
        {
            return;
        }

        _isOpen = false;
        ResumeWorld();
        RestoreCameraInput();
        RestoreGameplayControls();
        ReleaseCursorRequest();
        Time.timeScale = _previousTimeScale;
        Cursor.visible = _previousCursorVisible;
        Cursor.lockState = _previousCursorLockMode;
        GUI.FocusControl(string.Empty);
        _selectedTarget = null;
        _selectedTargetName = string.Empty;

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
        DrawSoftwareCursor();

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

        if (_selectedTarget != null)
        {
            Rect selectionRect = new Rect(outputRect.x, outputRect.y + Mathf.Min(outputRect.height - 30f, 68f), outputRect.width, 30f);
            GUI.Label(selectionRect, "Selected: " + _selectedTargetName, _statusStyle);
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
        ParseCommand(command);
        _input = string.Empty;
    }

    private void ParseCommand(string command)
    {
        string[] parts = command.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0)
        {
            return;
        }

        string name = parts[0].ToLowerInvariant();
        if (name == "cls")
        {
            _output.Clear();
            return;
        }
        if (name == "del")
        {
            DeleteSelectedObject();
            return;
        }
        if (name == "tame")
        {
            TameSelectedCreature();
            return;
        }

        _output.Add("Unknown command: " + parts[0]);
    }

    private void SelectObjectUnderMouse()
    {
        float panelHeight = Mathf.Clamp(Screen.height * 0.40f, 300f, 420f);
        if (Input.mousePosition.y <= panelHeight)
        {
            return;
        }

        Camera camera = Camera.main;
        if (camera == null)
        {
            try
            {
                PlayerController player = PlayerController.Instance;
                if (player != null)
                {
                    camera = player.camera;
                }
            }
            catch
            {
            }
        }

        if (camera == null)
        {
            _output.Add("No active camera found.");
            return;
        }

        Ray ray = camera.ScreenPointToRay(Input.mousePosition);
        if (!Physics.Raycast(ray, out RaycastHit hit, 10000f))
        {
            _selectedTarget = null;
            _selectedTargetName = string.Empty;
            _output.Add("No object selected.");
            return;
        }

        GameObject target = null;
        try
        {
            Character character = hit.collider.GetComponentInParent<Character>();
            if (character != null)
            {
                target = character.gameObject;
            }
        }
        catch
        {
        }

        if (target == null)
        {
            try
            {
                Creature creature = hit.collider.GetComponentInParent<Creature>();
                if (creature != null)
                {
                    target = creature.gameObject;
                }
            }
            catch
            {
            }
        }

        if (target == null)
        {
            target = hit.collider.gameObject;
        }

        if (target == hit.collider.gameObject)
        {
            try
            {
                EntityComponent entityComponent = hit.collider.GetComponentInParent<EntityComponent>();
                if (entityComponent != null)
                {
                    target = entityComponent.gameObject;
                }
            }
            catch
            {
            }
        }

        if (target == hit.collider.gameObject)
        {
            try
            {
                Entity entity = hit.collider.GetComponentInParent<Entity>();
                if (entity != null)
                {
                    target = entity.gameObject;
                }
            }
            catch
            {
            }
        }

        if (IsProtectedTarget(target))
        {
            _selectedTarget = null;
            _selectedTargetName = string.Empty;
            _output.Add("Selection blocked: protected game system or player object.");
            return;
        }

        _selectedTarget = target;
        _selectedTargetName = target.name;
        _output.Add("Selected: " + target.name);
    }

    private void DeleteSelectedObject()
    {
        if (_selectedTarget == null)
        {
            _output.Add("Nothing selected.");
            return;
        }

        GameObject target = _selectedTarget;
        if (IsProtectedTarget(target))
        {
            _selectedTarget = null;
            _selectedTargetName = string.Empty;
            _output.Add("Deletion blocked: protected game system or player object.");
            return;
        }

        string name = target.name;
        try
        {
            _pendingDelete = target;
            _pendingDeleteName = name;
            _selectedTarget = null;
            _selectedTargetName = string.Empty;
            _output.Add("Deletion queued: " + name);
        }
        catch (Exception ex)
        {
            _output.Add("Deletion failed: " + ex.Message);
        }
    }

    private void EnableDefaultEnemiesTameable()
    {
        try
        {
            Creature[] creatures = UnityEngine.Object.FindObjectsOfType<Creature>();
            if (creatures == null)
            {
                return;
            }

            foreach (Creature creature in creatures)
            {
                if (creature == null)
                {
                    continue;
                }

                bool isDefaultEnemy = creature.name.IndexOf("defaultenemy", StringComparison.OrdinalIgnoreCase) >= 0;
                if (!isDefaultEnemy)
                {
                    try
                    {
                        string creatureName = creature.CreatureName;
                        isDefaultEnemy = creatureName != null &&
                            creatureName.IndexOf("defaultenemy", StringComparison.OrdinalIgnoreCase) >= 0;
                    }
                    catch
                    {
                    }
                }

                if (isDefaultEnemy && !creature.tameable)
                {
                    creature.SetTameable(true);
                }
            }
        }
        catch (Exception ex)
        {
            ConsolePlugin.LoggerInstance?.LogWarning("Unable to configure DefaultEnemy tameability: " + ex.Message);
        }
    }

    private void TameSelectedCreature()
    {
        if (_selectedTarget == null)
        {
            _output.Add("Nothing selected.");
            return;
        }

        Creature creature = null;
        try
        {
            creature = _selectedTarget.GetComponentInParent<Creature>();
        }
        catch (Exception ex)
        {
            _output.Add("Tame failed: " + ex.Message);
            return;
        }

        if (creature == null)
        {
            _output.Add("Selected target is not a tameable creature.");
            return;
        }

        if (creature.isTamed)
        {
            _output.Add("Creature is already tamed: " + creature.name);
            return;
        }

        try
        {
            Character player = null;
            int playerTeam = 0;

            PlayerController playerController = PlayerController.Instance;
            if (playerController != null)
            {
                player = playerController.GetComponent<Character>();
                if (player == null)
                {
                    player = playerController.transform.GetComponentInParent<Character>();
                }

                if (player == null)
                {
                    player = UnityEngine.Object.FindObjectOfType<Character>();
                }

                if (player != null)
                {
                    playerTeam = player.team;
                }
            }

            creature.SetTameable(true);
            creature.isTamed = true;

            Character creatureCharacter = creature.Character;
            if (creatureCharacter != null)
            {
                creatureCharacter.team = playerTeam;
            }

            if (creatureCharacter != null)
            {
                Pawn creaturePawn = creatureCharacter.Pawn;
                if (creaturePawn != null)
                {
                    creaturePawn.team = playerTeam;
                }
            }

            if (player != null)
            {
                creature.SetTarget(player);
            }

            try
            {
                if (Creature.allTamedCreatures != null)
                {
                    if (!Creature.allTamedCreatures.Contains(creature))
                    {
                        Creature.allTamedCreatures.Add(creature);
                    }
                }
            }
            catch
            {
            }

            _output.Add("Tamed: " + creature.name);
        }
        catch (Exception ex)
        {
            creature.isTamed = false;
            creature.SetTameable(false);
            _output.Add("Tame failed: " + ex.Message);
        }
    }

    private bool IsProtectedTarget(GameObject target)
    {
        if (target == null)
        {
            return true;
        }

        Transform root = target.transform.root;
        if (root == null)
        {
            return true;
        }

        if (target.GetComponent<Camera>() != null || root.GetComponent<Camera>() != null)
        {
            return true;
        }

        try
        {
            Character character = target.GetComponentInParent<Character>();
            if (character != null && character.isPlayer)
            {
                return true;
            }
        }
        catch
        {
        }

        if (target.GetComponent<EntityManager>() != null || root.GetComponent<EntityManager>() != null ||
            target.GetComponent<PlayerController>() != null || root.GetComponent<PlayerController>() != null ||
            target.GetComponent<PlayerControlsInfo>() != null || root.GetComponent<PlayerControlsInfo>() != null)
        {
            return true;
        }

        string name = (target.name + " " + root.name).ToLowerInvariant();
        if (name.Contains("manager") || name.Contains("system") || name.Contains("eventsystem") ||
            name.Contains("camera") || name.Contains("player") || name.Contains("console"))
        {
            return true;
        }

        return false;
    }

    private void DrawSoftwareCursor()
    {
        if (_cursorTexture == null)
        {
            return;
        }

        Vector2 mousePosition = _cursorGuiPosition;
        float x = Mathf.Clamp(mousePosition.x, 0f, Screen.width - 21f);
        float y = Mathf.Clamp(mousePosition.y, 0f, Screen.height - 21f);

        GUI.color = new Color(0f, 0f, 0f, 0.85f);
        GUI.DrawTexture(new Rect(x - 7f, y - 1f, 21f, 5f), _cursorTexture);
        GUI.DrawTexture(new Rect(x - 1f, y - 7f, 5f, 21f), _cursorTexture);

        GUI.color = new Color(1f, 1f, 1f, 1f);
        GUI.DrawTexture(new Rect(x - 8f, y, 17f, 3f), _cursorTexture);
        GUI.DrawTexture(new Rect(x, y - 8f, 3f, 17f), _cursorTexture);
        GUI.color = Color.white;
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
        _cursorTexture = MakeTexture(new Color(1f, 1f, 1f, 0.95f));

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
