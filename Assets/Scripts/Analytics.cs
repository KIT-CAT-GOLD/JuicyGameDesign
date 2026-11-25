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
    [SerializeField] private string googleSheetWebAppUrl = "https://script.google.com/macros/s/AKfycbzdWCOafYJD82NYfStwdCTevsnxknCZA83C_SMBh-l38HQn3U5iDAzo58tkjVk_ahEQvg/exec";

    [Header("References")]
    [SerializeField] private PlayerInput playerInput;

    [Header("Settings")]
    [SerializeField] private string levelLabel = "Scene_01";

    private float sessionStartTime;
    private bool isTracking;
    private int boxDropCount;

    private readonly Dictionary<string, int> actionCounts = new Dictionary<string, int>();
    private readonly HashSet<string> devicesUsed = new HashSet<string>();

    [Serializable]
    private class AnalyticsPayload
    {
        public string sessionId;
        public string level;
        public string outcome;
        public float timeTaken;
        public int boxDrops;
        public string devicesUsed;
        public string inputsUsed;
    }

    private void Awake()
    {
        // Generate an 8-character unique ID once when the game boots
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
        boxDropCount = 0;
        actionCounts.Clear();
        devicesUsed.Clear();

        if (playerInput != null)
        {
            UpdateCurrentDevice(playerInput);
        }
    }

    // Call this whenever the box is dropped
    public void RecordDropBox()
    {
        if (!isTracking) return;
        boxDropCount++;
    }

    private void OnControlsChanged(PlayerInput input)
    {
        UpdateCurrentDevice(input);
    }

    private void UpdateCurrentDevice(PlayerInput input)
    {
        if (input == null) return;

        string scheme = string.IsNullOrEmpty(input.currentControlScheme)
            ? "Unknown"
            : input.currentControlScheme;

        string deviceName = input.devices.Count > 0
            ? input.devices[0].displayName
            : scheme;

        devicesUsed.Add($"{scheme} ({deviceName})");
    }

    private void OnActionChange(object obj, InputActionChange change)
    {
        if (!isTracking) return;

        if (change == InputActionChange.ActionPerformed && obj is InputAction action)
        {
            string actionName = action.name;

            if (!actionCounts.ContainsKey(actionName))
            {
                actionCounts[actionName] = 0;
            }

            actionCounts[actionName]++;

            if (action.activeControl != null && action.activeControl.device != null)
            {
                devicesUsed.Add(action.activeControl.device.displayName);
            }
        }
    }

    // Call this when the player reaches the goal, fails, or clicks Finish
    public void EndSession(string outcome = "Completed")
    {
        if (!isTracking) return;
        isTracking = false;

        float timeTaken = Mathf.Round((Time.time - sessionStartTime) * 100f) / 100f;
        string deviceSummary = string.Join(" | ", devicesUsed);

        List<string> inputEntries = new List<string>();
        foreach (var pair in actionCounts)
        {
            inputEntries.Add($"{pair.Key}: {pair.Value}");
        }
        string inputsSummary = string.Join("; ", inputEntries);

        AnalyticsPayload payload = new AnalyticsPayload
        {
            sessionId = SessionId,
            level = levelLabel,
            outcome = outcome,
            timeTaken = timeTaken,
            boxDrops = boxDropCount,
            devicesUsed = deviceSummary,
            inputsUsed = inputsSummary
        };

        StartCoroutine(PostToGoogleSheets(payload));
    }

    private IEnumerator PostToGoogleSheets(AnalyticsPayload payload)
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
                Debug.Log($"[Analytics] Session {SessionId} sent to Google Sheets!");
            }
            else
            {
                Debug.LogError($"[Analytics] Failed to send: {request.error}");
            }
        }
    }
}
