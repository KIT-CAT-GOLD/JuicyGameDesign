using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Networking;

public class Analytics : MonoBehaviour
{
    // Persists across scene loads for the entire browser playthrough
    public static string SessionId { get; private set; }

    [Header("Google Sheets Endpoint")]
    [Tooltip("Paste your deployed Google Apps Script Web App URL here")]
    [SerializeField] private string googleSheetWebAppUrl = "https://script.google.com/macros/s/AKfycbzb-4Q88DTnTJn8OUT2Nr1dsHeKRGlaTu3kySlnLpWEqSIdcFqqtE0k3rHoUWkZLKsAjQ/exec";

    public enum CarryControlMode { Toggle, Hold, Feather }

   
    [Header("References")]
    [SerializeField] private PlayerInput playerInput;

    [Header("Test Configuration")]
    [SerializeField] private string levelLabel = "Scene_A";
    [SerializeField] private CarryControlMode carryControlMode = CarryControlMode.Feather;
    [Tooltip("Exact name of your Interact action in the Input Actions asset")]
    [SerializeField] private string interactActionName = "Interact";

    private float sessionStartTime;
    private bool isTracking;

    // Carry & Box metrics
    private int pickupCount;
    private int intentionalDropCount;
    private int degradedDropCount;

    // Input tracking
    private int totalInputs;
    private int simultaneousPressCount;
    private int maxSimultaneousButtons;
    private string lastControlScheme = "Unknown";

    private readonly HashSet<string> devicesUsed = new HashSet<string>();
    private readonly Dictionary<string, int> buttonCounts = new Dictionary<string, int>();
    private readonly Dictionary<string, int> otherActionCounts = new Dictionary<string, int>();

    // Active button press tracking for hold duration & simultaneous press complexity
    private class ActivePress
    {
        public float startTime;
        public string actionName;
        public string buttonName;
        public string deviceName;
        public int simultaneousCountAtStart;
    }

    private readonly Dictionary<string, ActivePress> activePresses = new Dictionary<string, ActivePress>();
    private readonly List<RawInputEntry> rawLogs = new List<RawInputEntry>();

    // Interact-specific duration tracking
    private readonly List<float> interactHoldDurations = new List<float>();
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

    private void Awake()
    {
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
        isTracking = true;

        pickupCount = 0;
        intentionalDropCount = 0;
        degradedDropCount = 0;

        totalInputs = 0;
        simultaneousPressCount = 0;
        maxSimultaneousButtons = 0;

        devicesUsed.Clear();
        buttonCounts.Clear();
        otherActionCounts.Clear();
        activePresses.Clear();
        rawLogs.Clear();
        interactHoldDurations.Clear();

        if (playerInput != null)
        {
            UpdateCurrentDevice(playerInput);
        }
    }

    // --- Public Hooks for Carry Scripts ---
    public void SetCarryControlMode(CarryControlMode mode) => carryControlMode = mode;
    public void RecordPickup() { if (isTracking) pickupCount++; }
    public void RecordIntentionalDrop() { if (isTracking) intentionalDropCount++; }
    public void RecordDegradedDrop() { if (isTracking) degradedDropCount++; }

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

    private void OnActionChange(object obj, InputActionChange change)
    {
        if (!isTracking || !(obj is InputAction action)) return;

        // Ignore UI actions if you only want gameplay actions
        if (action.actionMap != null && action.actionMap.name == "UI") return;

        string actionName = action.name;
        string buttonName = action.activeControl != null ? action.activeControl.displayName : "Unknown";
        string deviceName = (action.activeControl != null && action.activeControl.device != null)
            ? action.activeControl.device.displayName
            : lastControlScheme;

        string pressKey = $"{actionName}_{buttonName}";

        // 1. Button / Key Pressed Down
        if (change == InputActionChange.ActionStarted)
        {
            totalInputs++;
            devicesUsed.Add(deviceName);

            string buttonSummaryKey = $"{actionName} ({buttonName})";
            if (!buttonCounts.ContainsKey(buttonSummaryKey))
                buttonCounts[buttonSummaryKey] = 0;
            buttonCounts[buttonSummaryKey]++;

            if (!string.Equals(actionName, interactActionName, StringComparison.OrdinalIgnoreCase))
            {
                if (!otherActionCounts.ContainsKey(actionName))
                    otherActionCounts[actionName] = 0;
                otherActionCounts[actionName]++;
            }

            // Track simultaneous presses
            int currentlyHeld = activePresses.Count + 1;
            if (currentlyHeld > 1)
            {
                simultaneousPressCount++;
            }
            if (currentlyHeld > maxSimultaneousButtons)
            {
                maxSimultaneousButtons = currentlyHeld;
            }

            activePresses[pressKey] = new ActivePress
            {
                startTime = Time.time,
                actionName = actionName,
                buttonName = buttonName,
                deviceName = deviceName,
                simultaneousCountAtStart = currentlyHeld
            };
        }
        // 2. Button / Key Released (Records Hold Duration)
        else if (change == InputActionChange.ActionCanceled)
        {
            if (activePresses.TryGetValue(pressKey, out ActivePress press))
            {
                float holdDuration = Mathf.Round((Time.time - press.startTime) * 1000f) / 1000f;
                activePresses.Remove(pressKey);

                if (string.Equals(press.actionName, interactActionName, StringComparison.OrdinalIgnoreCase))
                {
                    interactHoldDurations.Add(holdDuration);
                }

                rawLogs.Add(new RawInputEntry
                {
                    timeSinceStartSec = Mathf.Round((press.startTime - sessionStartTime) * 100f) / 100f,
                    actionName = press.actionName,
                    controlButton = press.buttonName,
                    device = press.deviceName,
                    holdDurationSec = holdDuration,
                    simultaneousButtonsHeld = press.simultaneousCountAtStart
                });
            }
        }
    }

    public void EndSession(string outcome)
    {
        if (!isTracking) return;

        // Flush any buttons still held down when the level ends
        foreach (var kvp in activePresses)
        {
            ActivePress press = kvp.Value;
            float holdDuration = Mathf.Round((Time.time - press.startTime) * 1000f) / 1000f;

            if (string.Equals(press.actionName, interactActionName, StringComparison.OrdinalIgnoreCase))
            {
                interactHoldDurations.Add(holdDuration);
            }

            rawLogs.Add(new RawInputEntry
            {
                timeSinceStartSec = Mathf.Round((press.startTime - sessionStartTime) * 100f) / 100f,
                actionName = press.actionName,
                controlButton = press.buttonName,
                device = press.deviceName,
                holdDurationSec = holdDuration,
                simultaneousButtonsHeld = press.simultaneousCountAtStart
            });
        }
        activePresses.Clear();
        isTracking = false;

        float timeTaken = Mathf.Max(0.01f, Mathf.Round((Time.time - sessionStartTime) * 100f) / 100f);

        // Calculate Interact duration stats
        int interactCount = interactHoldDurations.Count;
        float totalInteractHold = 0f;
        float maxInteractHold = 0f;

        foreach (float d in interactHoldDurations)
        {
            totalInteractHold += d;
            if (d > maxInteractHold) maxInteractHold = d;
        }
        float avgInteractHold = interactCount > 0 ? Mathf.Round((totalInteractHold / interactCount) * 1000f) / 1000f : 0f;
        FullAnalyticsPayload payload = new FullAnalyticsPayload
        {
            sessionId = SessionId,
            level = levelLabel,
            carryControlMode = carryControlMode.ToString(),
            outcome = outcome,
            timeTakenSec = timeTaken,
            controlScheme = lastControlScheme,
            devicesUsed = string.Join(" | ", devicesUsed),
            totalInputs = totalInputs,
            inputsPerSec = Mathf.Round((totalInputs / timeTaken) * 100f) / 100f,
            simultaneousPressCount = simultaneousPressCount,
            maxSimultaneousButtons = maxSimultaneousButtons,
            buttonsUsedSummary = FormatDictionary(buttonCounts),
            otherActionCounts = FormatDictionary(otherActionCounts),
            interactPressCount = interactCount,
            interactPressesPerSec = Mathf.Round((interactCount / timeTaken) * 100f) / 100f,
            avgInteractHoldSec = avgInteractHold,
            maxInteractHoldSec = Mathf.Round(maxInteractHold * 1000f) / 1000f,
            totalInteractHoldSec = Mathf.Round(totalInteractHold * 100f) / 100f,
            pickupCount = pickupCount,
            intentionalDropCount = intentionalDropCount,
            degradedDropCount = degradedDropCount,
            rawLogs = rawLogs
        };
        StartCoroutine(PostToGoogleSheets(payload));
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
    private IEnumerator PostToGoogleSheets(FullAnalyticsPayload payload)
    {
        if (string.IsNullOrEmpty(googleSheetWebAppUrl) || googleSheetWebAppUrl.Contains("YOUR_SCRIPT_ID"))
        {
            Debug.LogWarning("[Analytics] Google Sheet Web App URL is not set.");
            yield break;
        }
        string json = JsonUtility.ToJson(payload);
        byte[] bodyRaw = Encoding.UTF8.GetBytes(json);
        using (UnityWebRequest request = new UnityWebRequest(googleSheetWebAppUrl, "POST"))
        {
            request.uploadHandler = new UploadHandlerRaw(bodyRaw);
            request.downloadHandler = new DownloadHandlerBuffer();
            request.SetRequestHeader("Content-Type", "text/plain;charset=utf-8");
            yield return request.SendWebRequest();
            if (request.result == UnityWebRequest.Result.Success)
            {
                Debug.Log($"[Analytics] Session {SessionId} logged across all 3 sheets!");
                Debug.Log($"[Analytics] Response: {request.downloadHandler.text}");
            }
            else
            {
                Debug.LogError($"[Analytics] Upload failed: {request.error}");
            }
        }
    }
}
