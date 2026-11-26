using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Networking;
using UnityEngine.Scripting;

public class Analytics : MonoBehaviour
{
    static private Analytics instance;
    static public Analytics Instance
    {
        get
        {
            if (instance == null)
            {
                Debug.LogError("No Analytics");
            }
            return instance;
        }
    }


    // Persists across scene loads for the entire browser playthrough
    public static string SessionId { get; private set; }

    [Header("Google Sheets Endpoint")]
    [Tooltip("Paste your deployed Google Apps Script Web App URL here")]
    [SerializeField] private string googleSheetWebAppUrl = "https://script.google.com/macros/s/AKfycbwn4T5Pr3FXBUufcGI-H67e7QU_Ym1P_u6zjwuiEa8TBWiY7lyandL8FuKzd9zS8UAEJw/exec";

    public enum CarryControlMode { Toggle, Hold, Feather }

   
    [Header("References")]
    [SerializeField] private PlayerInput playerInput;

    [Header("Test Configuration")]
    [SerializeField] private string levelLabel = "Scene_A";
    [SerializeField] private CarryControlMode carryControlMode = CarryControlMode.Feather;
    [Tooltip("Exact name of your Interact action in the Input Actions asset")]
    [SerializeField] private string interactActionName = "Interact";
    [SerializeField] private string moveActionName = "Move";

    private const int MaxTimelineEvents = 5000;

    private float sessionStartTime;
    private bool isTracking;
    private float lastStateTime;

    // Carry & Box metrics
    private bool isCarrying;
    private int pickupCount;
    private int intentionalDropCount;
    private int degradedDropCount;

    // Input tracking
    private int totalInputs;
    private int simultaneousPressCount;
    private int maxSimultaneousButtons;
    private string lastControlScheme = "Unknown";
    private int lastMoveDirX;

    //Summaries 
    private float carryTimeSec;
    private float interactTotalHoldSec;
    private float interactOverlapSec;
    private int totalButtonPresses;
    private int carryButtonPresses;
    private int actionsTriggeredDuringInteract;
    private int boxesDelivered;

    private readonly HashSet<string> devicesUsed = new HashSet<string>();
    //private readonly Dictionary<string, int> buttonCounts = new Dictionary<string, int>();
    //private readonly Dictionary<string, int> otherActionCounts = new Dictionary<string, int>();
    private readonly List<float> interactHoldDurations = new List<float>();
    private readonly List<TimelineEvent> eventLog = new List<TimelineEvent>();

    // Active button press tracking for hold duration & simultaneous press complexity
    private class ActivePress
    {
        public float startTime;
        public string actionName;
        public string controlName; 
        //public string buttonName;
        //public string deviceName;
        //public int simultaneousCountAtStart;
    }

    private readonly Dictionary<Guid, ActivePress> activePresses = new Dictionary<Guid, ActivePress>();
    //private readonly List<RawInputEntry> rawLogs = new List<RawInputEntry>();

    [Serializable]
    [Preserve]
    public class TimelineEvent
    {
        public float t;              // Seconds since session start
        public string type;          // "Input" or "GameEvent"
        public string name;          // Action name ("Interact", "Jump") or Event ("Box_Pickup")
        public string phase;         // "Started", "Canceled", "DirChange", "Triggered"
        public string control;       // Physical key/button ("E", "Space", "South Button")
        public string value;         // Optional axis/detail (e.g. "-1" / "1" for Move X)
        public float holdSec;        // Populated on Canceled rows (0 otherwise)
        public bool isCarrying;      // Whether the player was carrying a box at this instant
        public int heldCount;        // Total gameplay actions held at this instant
        public string activeInputs;  // Exact combination held (e.g. "Interact+Jump+Move")
    }

    // Interact-specific duration tracking
    [UnityEngine.Scripting.Preserve]

    [Serializable]
    private class RawInputEntry
    {
        public float timeSinceStartSec;
        public string actionName;
        public string controlButton;
        public string device;
        public float holdDurationSec;
        public int simultaneousButtonsHeld;
    }
    [UnityEngine.Scripting.Preserve]

    [Serializable]
    private class FullAnalyticsPayload
    {
        public string sessionId;
        public string level;
        public string carryControlMode;
        public string outcome;
        public float timeTakenSec;
        public string controlScheme;
        public string devicesUsed;
        public int totalInputs;
        public float inputsPerSec;
        public int simultaneousPressCount;
        public int maxSimultaneousButtons;
        public string buttonsUsedSummary;
        public string otherActionCounts;

        // InteractMetrics fields
        public int interactPressCount;
        public float interactPressesPerSec;
        public float avgInteractHoldSec;
        public float maxInteractHoldSec;
        public float totalInteractHoldSec;
        public int pickupCount;
        public int intentionalDropCount;
        public int degradedDropCount;

        // Raw logs
        public List<RawInputEntry> rawLogs;
    }

    [Serializable]
    [Preserve]
    private class SessionPayload
    {
        public string sessionId;
        public string level;
        public string carryControlMode;
        public string outcome;
        public float totalDurationSec;
        public float carryTimeSec;
        public string controlScheme;
        public string devicesUsed;

        // Complexity & chording summary
        public int totalButtonPresses;
        public float carryInputsPerSec;
        public int interactPressCount;
        public float interactPressesPerCarrySec;
        public float interactAvgHoldSec;
        public float interactMaxHoldSec;
        public float interactTotalHoldSec;
        public float interactOverlapSec;
        public float interactOverlapPct;
        public int actionsTriggeredDuringInteract;
        public int maxSimultaneousButtons;

        // Box outcomes
        public int pickupCount;
        public int intentionalDropCount;
        public int degradedDropCount;
        public int boxesDelivered;

        // Full chronological log
        public List<TimelineEvent> events;
    }

    private void Awake()
    {
        if (instance != null)
        {
            Destroy(this.gameObject);
        }
        else
        {
            instance = this;
        }

        if (string.IsNullOrEmpty(SessionId))
        {
            SessionId = Guid.NewGuid().ToString("N").Substring(0, 8).ToUpper();
        }
    }

    private void OnEnable()
    {
        StartSession();
        InputSystem.onActionChange += OnActionChange;

        if (playerInput != null)
        {
            playerInput.onControlsChanged += OnControlsChanged;
            UpdateCurrentDevice(playerInput);
        }
    }

    private void OnDisable()
    {
        InputSystem.onActionChange -= OnActionChange;

        if (playerInput != null)
        {
            playerInput.onControlsChanged -= OnControlsChanged;
        }
    }

    public void StartSession()
    {
        sessionStartTime = Time.time;
        lastStateTime = sessionStartTime;
        isTracking = true;
        
        isCarrying = false;
        lastMoveDirX = 0;

        carryTimeSec = 0f;
        interactTotalHoldSec = 0f;
        interactOverlapSec = 0f;
        totalButtonPresses = 0;
        carryButtonPresses = 0;
        actionsTriggeredDuringInteract = 0;
        maxSimultaneousButtons = 0;
        pickupCount = 0;
        intentionalDropCount = 0;
        degradedDropCount = 0;
        boxesDelivered = 0;

  
        //totalInputs = 0;
        //simultaneousPressCount = 0;
        //maxSimultaneousButtons = 0;

        devicesUsed.Clear();
        interactHoldDurations.Clear();
        activePresses.Clear();
        eventLog.Clear();
        //buttonCounts.Clear();
        //otherActionCounts.Clear();
        //activePresses.Clear();
        //rawLogs.Clear();
        //interactHoldDurations.Clear();

        if (playerInput != null)
        {
            UpdateCurrentDevice(playerInput);
        }
    }

    // --- Public Hooks for Carry Scripts ---
    public void SetCarryControlMode(CarryControlMode mode) => carryControlMode = mode;
    public void RecordPickup(string boxName = "")
    {
        if (!isTracking) return;
        UpdateAccumulators(Time.time);
        isCarrying = true;
        pickupCount++;
        LogGameEvent("Box_Pickup",boxName);
    }
    public void RecordIntentionalDrop(string boxName = "")
    {
        if (!isTracking) return;
        UpdateAccumulators(Time.time);
        isCarrying = false;
        intentionalDropCount++;
        LogGameEvent("Box_IntentionalDrop", boxName);
    }

    public void RecordDegradedDrop(string boxName = "")
    {
        if (!isTracking) return;
        UpdateAccumulators(Time.time);
        isCarrying = false;
        degradedDropCount++;
        LogGameEvent("Box_DegradedDrop", boxName);
    }
    public void RecordBoxDelivered(string boxName ="")
    {
        if (!isTracking) return;
        UpdateAccumulators(Time.time);
        isCarrying = false;
        boxesDelivered++;
        string detail = string.IsNullOrEmpty(boxName)
        ? boxesDelivered.ToString(CultureInfo.InvariantCulture)
        : boxName;
        LogGameEvent("Box_Delivered", detail);
    }
    public void LogGameEvent(string eventName, string detail = "")
    {
        if (!isTracking || eventLog.Count >= MaxTimelineEvents) return;

        eventLog.Add(new TimelineEvent
        {
            t = Round4(Time.time - sessionStartTime),
            type = "GameEvent",
            name = eventName,
            phase = "Triggered",
            control = "",
            value = detail,
            holdSec = 0f,
            isCarrying = isCarrying,
            heldCount = activePresses.Count,
            activeInputs = GetActiveInputsString()
        });
    }

    private void OnControlsChanged(PlayerInput input)
    {
        UpdateCurrentDevice(input);
    }

    private void UpdateCurrentDevice(PlayerInput input)
    {
        if (input == null) return;

        lastControlScheme = string.IsNullOrEmpty(input.currentControlScheme)
            ? "Unknown"
            : input.currentControlScheme;

        if (input.devices.Count > 0)
        {
            devicesUsed.Add(input.devices[0].displayName);
        }
    }

    private void UpdateAccumulators(float now)
    {
        float dt = Mathf.Max(0f, now - lastStateTime);
        lastStateTime = now;

        if (isCarrying)
            carryTimeSec += dt;

        if (IsActionHeld(interactActionName))
        {
            interactTotalHoldSec += dt;
            if (activePresses.Count >= 2)
                interactOverlapSec += dt;
        }
    }
    private bool IsActionHeld(string actionName)
    {
        foreach (var press in activePresses.Values)
        {
            if (string.Equals(press.actionName, actionName, StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }

    private string GetActiveInputsString()
    {
        if (activePresses.Count == 0) return "";

        List<string> names = new List<string>(activePresses.Count);
        foreach (var press in activePresses.Values)
            names.Add(press.actionName);

        names.Sort(StringComparer.Ordinal);
        return string.Join("+", names);
    }

    //private void OnActionChange(object obj, InputActionChange change)
    //{
    //    if (!isTracking || !(obj is InputAction action)) return;

    //    // Ignore UI actions if you only want gameplay actions
    //    if (action.actionMap != null && action.actionMap.name == "UI") return;

    //    string actionName = action.name;
    //    string buttonName = action.activeControl != null ? action.activeControl.displayName : "Unknown";
    //    string deviceName = (action.activeControl != null && action.activeControl.device != null)
    //        ? action.activeControl.device.displayName
    //        : lastControlScheme;

    //    string pressKey = $"{actionName}_{buttonName}";

    //    // 1. Button / Key Pressed Down
    //    if (change == InputActionChange.ActionStarted)
    //    {
    //        totalInputs++;
    //        devicesUsed.Add(deviceName);

    //        string buttonSummaryKey = $"{actionName} ({buttonName})";
    //        if (!buttonCounts.ContainsKey(buttonSummaryKey))
    //            buttonCounts[buttonSummaryKey] = 0;
    //        buttonCounts[buttonSummaryKey]++;

    //        if (!string.Equals(actionName, interactActionName, StringComparison.OrdinalIgnoreCase))
    //        {
    //            if (!otherActionCounts.ContainsKey(actionName))
    //                otherActionCounts[actionName] = 0;
    //            otherActionCounts[actionName]++;
    //        }

    //        // Track simultaneous presses
    //        int currentlyHeld = activePresses.Count + 1;
    //        if (currentlyHeld > 1)
    //        {
    //            simultaneousPressCount++;
    //        }
    //        if (currentlyHeld > maxSimultaneousButtons)
    //        {
    //            maxSimultaneousButtons = currentlyHeld;
    //        }

    //        activePresses[pressKey] = new ActivePress
    //        {
    //            startTime = Time.time,
    //            actionName = actionName,
    //            buttonName = buttonName,
    //            deviceName = deviceName,
    //            simultaneousCountAtStart = currentlyHeld
    //        };
    //    }
    //    // 2. Button / Key Released (Records Hold Duration)
    //    else if (change == InputActionChange.ActionCanceled)
    //    {
    //        if (activePresses.TryGetValue(pressKey, out ActivePress press))
    //        {
    //            float holdDuration = Mathf.Round((Time.time - press.startTime) * 1000f) / 1000f;
    //            activePresses.Remove(pressKey);

    //            if (string.Equals(press.actionName, interactActionName, StringComparison.OrdinalIgnoreCase))
    //            {
    //                interactHoldDurations.Add(holdDuration);
    //            }

    //            rawLogs.Add(new RawInputEntry
    //            {
    //                timeSinceStartSec = Mathf.Round((press.startTime - sessionStartTime) * 100f) / 100f,
    //                actionName = press.actionName,
    //                controlButton = press.buttonName,
    //                device = press.deviceName,
    //                holdDurationSec = holdDuration,
    //                simultaneousButtonsHeld = press.simultaneousCountAtStart
    //            });
    //        }
    //    }
    //}
    private void OnActionChange(object obj, InputActionChange change)
    {
        if (!isTracking || !(obj is InputAction action)) return;

        // Ignore UI actions and continuous Look actions
        if (action.actionMap != null && action.actionMap.name == "UI") return;
        if (string.Equals(action.name, "Look", StringComparison.OrdinalIgnoreCase)) return;

        float now = Time.time;
        bool isMove = string.Equals(action.name, moveActionName, StringComparison.OrdinalIgnoreCase);

        if (change == InputActionChange.ActionStarted)
        {
            // Prevent duplicate Started entries for the same action ID
            if (activePresses.ContainsKey(action.id)) return;

            UpdateAccumulators(now);

            bool isInteract = string.Equals(action.name, interactActionName, StringComparison.OrdinalIgnoreCase);
            if (!isInteract && IsActionHeld(interactActionName))
                actionsTriggeredDuringInteract++;

            string controlName = action.activeControl != null ? action.activeControl.displayName : "Unknown";
            if (action.activeControl?.device != null)
                devicesUsed.Add(action.activeControl.device.displayName);

            activePresses[action.id] = new ActivePress
            {
                startTime = now,
                actionName = action.name,
                controlName = controlName
            };

            totalButtonPresses++;
            if (isCarrying) carryButtonPresses++;

            if (activePresses.Count > maxSimultaneousButtons)
                maxSimultaneousButtons = activePresses.Count;

            string valStr = ReadAxisValue(action, out int dirX);
            if (isMove) lastMoveDirX = dirX;

            AddInputEvent(now, action.name, "Started", controlName, valStr, 0f);
        }
        else if (change == InputActionChange.ActionCanceled)
        {
            UpdateAccumulators(now);

            if (activePresses.TryGetValue(action.id, out ActivePress press))
            {
                float holdDuration = Round4(now - press.startTime);
                activePresses.Remove(action.id);

                if (string.Equals(press.actionName, interactActionName, StringComparison.OrdinalIgnoreCase))
                    interactHoldDurations.Add(holdDuration);

                if (isMove) lastMoveDirX = 0;

                AddInputEvent(now, press.actionName, "Canceled", press.controlName, "", holdDuration);
            }
        }
        else if (change == InputActionChange.ActionPerformed && isMove)
        {
            // Log Move direction reversals (e.g. Left <-> Right without releasing) without 60fps spam
            string valStr = ReadAxisValue(action, out int dirX);
            if (dirX != 0 && dirX != lastMoveDirX)
            {
                lastMoveDirX = dirX;
                string controlName = action.activeControl != null ? action.activeControl.displayName : "Move";
                AddInputEvent(now, action.name, "DirChange", controlName, valStr, 0f);
            }
        }
    }

    private void AddInputEvent(float now, string actionName, string phase, string control, string value, float holdSec)
    {
        if (eventLog.Count >= MaxTimelineEvents) return;

        eventLog.Add(new TimelineEvent
        {
            t = Round4(now - sessionStartTime),
            type = "Input",
            name = actionName,
            phase = phase,
            control = control,
            value = value,
            holdSec = holdSec,
            isCarrying = isCarrying,
            heldCount = activePresses.Count,
            activeInputs = GetActiveInputsString()
        });
    }

    private string ReadAxisValue(InputAction action, out int dirX)
    {
        dirX = 0;
        if (action.expectedControlType == "Vector2")
        {
            Vector2 v = action.ReadValue<Vector2>();
            dirX = v.x > 0.25f ? 1 : (v.x < -0.25f ? -1 : 0);
            return $"{v.x.ToString("0.##", CultureInfo.InvariantCulture)},{v.y.ToString("0.##", CultureInfo.InvariantCulture)}";
        }
        if (action.expectedControlType == "Axis")
        {
            float v = action.ReadValue<float>();
            dirX = v > 0.25f ? 1 : (v < -0.25f ? -1 : 0);
            return v.ToString("0.##", CultureInfo.InvariantCulture);
        }
        return "";
    }

    //public void EndSession(string outcome)
    //{
    //    if (!isTracking) return;

    //    // Flush any buttons still held down when the level ends
    //    foreach (var kvp in activePresses)
    //    {
    //        ActivePress press = kvp.Value;
    //        float holdDuration = Mathf.Round((Time.time - press.startTime) * 1000f) / 1000f;

    //        if (string.Equals(press.actionName, interactActionName, StringComparison.OrdinalIgnoreCase))
    //        {
    //            interactHoldDurations.Add(holdDuration);
    //        }

    //        rawLogs.Add(new RawInputEntry
    //        {
    //            timeSinceStartSec = Mathf.Round((press.startTime - sessionStartTime) * 100f) / 100f,
    //            actionName = press.actionName,
    //            controlButton = press.buttonName,
    //            device = press.deviceName,
    //            holdDurationSec = holdDuration,
    //            simultaneousButtonsHeld = press.simultaneousCountAtStart
    //        });
    //    }
    //    activePresses.Clear();
    //    isTracking = false;

    //    float timeTaken = Mathf.Max(0.01f, Mathf.Round((Time.time - sessionStartTime) * 100f) / 100f);

    //    // Calculate Interact duration stats
    //    int interactCount = interactHoldDurations.Count;
    //    float totalInteractHold = 0f;
    //    float maxInteractHold = 0f;

    //    foreach (float d in interactHoldDurations)
    //    {
    //        totalInteractHold += d;
    //        if (d > maxInteractHold) maxInteractHold = d;
    //    }
    //    float avgInteractHold = interactCount > 0 ? Mathf.Round((totalInteractHold / interactCount) * 1000f) / 1000f : 0f;
    //    FullAnalyticsPayload payload = new FullAnalyticsPayload
    //    {
    //        sessionId = SessionId,
    //        level = levelLabel,
    //        carryControlMode = carryControlMode.ToString(),
    //        outcome = outcome,
    //        timeTakenSec = timeTaken,
    //        controlScheme = lastControlScheme,
    //        devicesUsed = string.Join(" | ", devicesUsed),
    //        totalInputs = totalInputs,
    //        inputsPerSec = Mathf.Round((totalInputs / timeTaken) * 100f) / 100f,
    //        simultaneousPressCount = simultaneousPressCount,
    //        maxSimultaneousButtons = maxSimultaneousButtons,
    //        buttonsUsedSummary = FormatDictionary(buttonCounts),
    //        otherActionCounts = FormatDictionary(otherActionCounts),
    //        interactPressCount = interactCount,
    //        interactPressesPerSec = Mathf.Round((interactCount / timeTaken) * 100f) / 100f,
    //        avgInteractHoldSec = avgInteractHold,
    //        maxInteractHoldSec = Mathf.Round(maxInteractHold * 1000f) / 1000f,
    //        totalInteractHoldSec = Mathf.Round(totalInteractHold * 100f) / 100f,
    //        pickupCount = pickupCount,
    //        intentionalDropCount = intentionalDropCount,
    //        degradedDropCount = degradedDropCount,
    //        rawLogs = rawLogs
    //    };
    //    StartCoroutine(PostToGoogleSheets(payload));
    //}
    public void EndSession(string outcome, Action onComplete = null)
    {
        if (!isTracking)
        {
            onComplete?.Invoke();
            return;
        }

        float now = Time.time;
        UpdateAccumulators(now);

        // Flush any buttons still held down when the level ends
        List<ActivePress> remaining = new List<ActivePress>(activePresses.Values);
        activePresses.Clear();

        foreach (ActivePress press in remaining)
        {
            float holdDuration = Round4(now - press.startTime);

            if (string.Equals(press.actionName, interactActionName, StringComparison.OrdinalIgnoreCase))
                interactHoldDurations.Add(holdDuration);

            AddInputEvent(now, press.actionName, "Canceled_OnEnd", press.controlName, "", holdDuration);
        }

        isTracking = false;

        float totalDuration = Mathf.Max(0.01f, Round3(now - sessionStartTime));

        int interactCount = interactHoldDurations.Count;
        float maxInteractHold = 0f;
        float sumInteractHold = 0f;
        foreach (float d in interactHoldDurations)
        {
            sumInteractHold += d;
            if (d > maxInteractHold) maxInteractHold = d;
        }

        float avgInteractHold = interactCount > 0 ? Round3(sumInteractHold / interactCount) : 0f;
        float carryInputsPerSec = carryTimeSec > 0.01f ? Round2(carryButtonPresses / carryTimeSec) : 0f;
        float interactPerCarrySec = carryTimeSec > 0.01f ? Round2(interactCount / carryTimeSec) : 0f;
        float overlapPct = interactTotalHoldSec > 0.001f
            ? Round2((interactOverlapSec / interactTotalHoldSec) * 100f)
            : 0f;

        SessionPayload payload = new SessionPayload
        {
            sessionId = SessionId,
            level = levelLabel,
            carryControlMode = carryControlMode.ToString(),
            outcome = outcome,
            totalDurationSec = totalDuration,
            carryTimeSec = Round2(carryTimeSec),
            controlScheme = lastControlScheme,
            devicesUsed = string.Join(" | ", devicesUsed),
            totalButtonPresses = totalButtonPresses,
            carryInputsPerSec = carryInputsPerSec,
            interactPressCount = interactCount,
            interactPressesPerCarrySec = interactPerCarrySec,
            interactAvgHoldSec = avgInteractHold,
            interactMaxHoldSec = Round3(maxInteractHold),
            interactTotalHoldSec = Round2(interactTotalHoldSec),
            interactOverlapSec = Round2(interactOverlapSec),
            interactOverlapPct = overlapPct,
            actionsTriggeredDuringInteract = actionsTriggeredDuringInteract,
            maxSimultaneousButtons = maxSimultaneousButtons,
            pickupCount = pickupCount,
            intentionalDropCount = intentionalDropCount,
            degradedDropCount = degradedDropCount,
            boxesDelivered = boxesDelivered,
            events = eventLog
        };

        StartCoroutine(PostToGoogleSheets(payload, onComplete));
    }


    private string FormatDictionary(Dictionary<string, int> dict)
    {
        List<string> entries = new List<string>();

        foreach (var pair in dict)
        {
            entries.Add($"{pair.Key}: {pair.Value}");
        }

        return string.Join("; ", entries);
    }
    
    private IEnumerator PostToGoogleSheets(SessionPayload payload, Action onComplete)
    {
        if (string.IsNullOrEmpty(googleSheetWebAppUrl) || googleSheetWebAppUrl.Contains("YOUR_WEB_APP_URL"))
        {
            Debug.LogWarning("[Analytics] Google Sheet Web App URL is not set.");
            onComplete?.Invoke();
            yield break;
        }

        string json = JsonUtility.ToJson(payload);
        byte[] bodyRaw = Encoding.UTF8.GetBytes(json);

        using (UnityWebRequest request = new UnityWebRequest(googleSheetWebAppUrl, "POST"))
        {
            request.uploadHandler = new UploadHandlerRaw(bodyRaw);
            request.downloadHandler = new DownloadHandlerBuffer();
            // text/plain avoids WebGL CORS preflight OPTIONS failure with Google Apps Script
            request.SetRequestHeader("Content-Type", "text/plain;charset=utf-8");
            request.timeout = 10;

            yield return request.SendWebRequest();

            if (request.result == UnityWebRequest.Result.Success)
            Debug.Log($"[Analytics] Session {SessionId} server response: {request.downloadHandler.text}");
            else
                Debug.LogError($"[Analytics] Upload failed: {request.error}");
        }

        onComplete?.Invoke();
    }

    private static float Round2(float v) => (float)Math.Round(v, 2);
    private static float Round3(float v) => (float)Math.Round(v, 3);
    private static float Round4(float v) => (float)Math.Round(v, 4);

}
