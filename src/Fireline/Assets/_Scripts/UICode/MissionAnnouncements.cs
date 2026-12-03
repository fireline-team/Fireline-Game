using System.Collections.Generic;
using Fireline.Missions;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>Scene-local, keyed announcements. Gameplay systems can Post additional important messages.</summary>
[DisallowMultipleComponent]
public sealed class MissionAnnouncements : MonoBehaviour
{
    [SerializeField, Range(16, 64)] private int fontSize = 30;
    [SerializeField, Min(1)] private float messageDuration = 6;
    [SerializeField, Min(240)] private float bannerWidth = 680;
    private sealed class Message
    {
        public string Key, Text;
        public Color Color;
        public float Until;
        public int Priority;
    }
    private readonly List<Message> messages = new List<Message>();
    private readonly Dictionary<PlayerHealth, bool> players = new Dictionary<PlayerHealth, bool>();
    private readonly List<PlayerHealth> departed = new List<PlayerHealth>();
    private readonly List<RectTransform> panels = new List<RectTransform>();
    private readonly List<TextMeshProUGUI> labels = new List<TextMeshProUGUI>();
    private FireRescueMission mission;
    private GameObject root;
    private int run = -1, completed, lost, saved;
    private FireRescueMission.Phase phase;
    private static readonly Color Warning = new Color32(255, 153, 70, 255);
    private static readonly Color Danger = new Color32(255, 89, 89, 255);
    private static readonly Color Success = new Color32(85, 229, 237, 255);

    public void Post(string key, string text, Color color, int priority = 0, float duration = -1)
    {
        if (string.IsNullOrWhiteSpace(text)) return;
        var message = messages.Find(m => m.Key == key);
        if (message == null)
        {
            if (messages.Count >= 16) messages.RemoveAt(0);
            message = new Message { Key = key }; messages.Add(message);
        }
        message.Text = text; message.Color = color; message.Priority = priority;
        message.Until = Time.time + (duration < 0 ? messageDuration : duration);
    }

    private void Awake()
    {
        mission = GetComponent<FireRescueMission>();
        root = new GameObject("Mission announcements", typeof(RectTransform), typeof(Canvas), typeof(CanvasGroup));
        root.transform.SetParent(transform, false);
        var canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 98;
        var group = root.GetComponent<CanvasGroup>(); group.interactable = group.blocksRaycasts = false;
        for (int i = 0; i < 3; i++)
        {
            var panel = new GameObject("Announcement", typeof(RectTransform), typeof(Image)).GetComponent<RectTransform>();
            panel.SetParent(root.transform, false);
            panel.anchorMin = panel.anchorMax = panel.pivot = new Vector2(0.5f, 1);
            panel.GetComponent<Image>().color = new Color32(10, 15, 21, 245);
            panel.GetComponent<Image>().raycastTarget = false;
            ScreenEdgeObstacle.Attach(panel.gameObject);
            var label = new GameObject("Message", typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
            label.transform.SetParent(panel, false);
            label.font = TMP_Settings.defaultFontAsset; // Same font source as MinimapMissionHud.
            label.enableAutoSizing = false; label.richText = false; label.raycastTarget = false;
            label.alignment = TextAlignmentOptions.Center;
            label.rectTransform.anchorMin = Vector2.zero; label.rectTransform.anchorMax = Vector2.one;
            label.rectTransform.offsetMin = new Vector2(16, 8); label.rectTransform.offsetMax = new Vector2(-16, -8);
            panels.Add(panel); labels.Add(label); panel.gameObject.SetActive(false);
        }
    }
    private void OnEnable() { if (root != null) root.SetActive(true); }
    private void OnDisable() { if (root != null) root.SetActive(false); }

    private void Update()
    {
        ObserveMission();
        ObservePlayers();
        messages.RemoveAll(m => Time.time >= m.Until);
        messages.Sort((a, b) => { int priority = b.Priority.CompareTo(a.Priority); return priority != 0 ? priority : b.Until.CompareTo(a.Until); });
        float y = 24;
        float width = Mathf.Min(bannerWidth, Screen.width - 32);
        for (int i = 0; i < panels.Count; i++)
        {
            bool show = i < messages.Count;
            panels[i].gameObject.SetActive(show);
            if (!show) continue;
            labels[i].text = messages[i].Text; labels[i].color = messages[i].Color;
            labels[i].fontSize = fontSize;
            float height = labels[i].GetPreferredValues(messages[i].Text, Mathf.Max(1, width - 32), 1000).y + 20;
            panels[i].sizeDelta = new Vector2(width, height);
            panels[i].anchoredPosition = new Vector2(0, -y); y += height + 8;
        }
    }

    private void ObserveMission()
    {
        if (mission == null) return;
        if (run != mission.RunVersion)
        {
            run = mission.RunVersion; messages.Clear(); players.Clear();
            completed = lost = saved = 0; phase = FireRescueMission.Phase.NotStarted;
        }
        if (mission.State == FireRescueMission.Phase.NotStarted || mission.State == FireRescueMission.Phase.InvalidSetup) return;
        // A stable key updates the countdown in place, rather than queuing a message every second.
        string danger = mission.RescueAlert;
        if (!string.IsNullOrEmpty(danger)) Post("civilian-danger", danger, Warning, 2, 0.5f);
        else messages.RemoveAll(m => m.Key == "civilian-danger");
        if (mission.CiviliansLost > lost) Post("civilian-lost", "Civilian lost — protect the remaining survivors!", Danger, 2);
        if (mission.CiviliansSaved > saved) Post("civilian-saved", "Civilian safely evacuated!", Success);
        if (mission.CompletedObjectives > completed && mission.State == FireRescueMission.Phase.Objective)
            Post("objective-complete", "Objective complete — move to the next objective. Escort any survivors to extraction.", Success, 1);
        if (mission.State != phase)
        {
            if (mission.State == FireRescueMission.Phase.Evacuate)
                Post("extraction", "All objectives complete! Escort survivors and bring the whole team to extraction.", Success, 2, 10);
            if (mission.State == FireRescueMission.Phase.Complete)
                Post("mission-complete", "Mission complete — team evacuated!", Success, 3, 10);
        }
        completed = mission.CompletedObjectives; lost = mission.CiviliansLost; saved = mission.CiviliansSaved; phase = mission.State;
    }

    private void ObservePlayers()
    {
        foreach (var player in PlayerHealth.ActivePlayers)
        {
            if (player == null || !player.isActiveAndEnabled || player.gameObject.scene != gameObject.scene) continue;
            bool known = players.TryGetValue(player, out bool wasDown);
            var input = player.GetComponent<PlayerInput>();
            string name = input != null ? $"Player {input.playerIndex + 1}" : "Teammate";
            if (player.IsDowned && (!known || !wasDown))
                Post($"player-{player.GetEntityId()}", $"{name} down! Spray them to revive.", Danger, 3);
            else if (known && wasDown && !player.IsDowned)
                Post($"player-{player.GetEntityId()}", $"{name} revived — back in action!", Success, 1);
            players[player] = player.IsDowned;
        }
        departed.Clear();
        foreach (var player in players.Keys)
            if (player == null || !player.isActiveAndEnabled) departed.Add(player);
        foreach (var player in departed) players.Remove(player);
    }
}
