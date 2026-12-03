using System.Collections;
using System.Linq;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.TestTools;

public class MissionAnnouncementsTests
{
    private GameObject root;
    [UnityTearDown]
    public IEnumerator Cleanup() { if (root != null) Object.Destroy(root); yield return null; }

    [UnityTest]
    public IEnumerator MessagesReplaceByKeyUseMinimapFontAndExpire()
    {
        root = new GameObject("Announcements test");
        var announcements = root.AddComponent<MissionAnnouncements>();
        announcements.Post("danger", "Civilian in danger: 10s", Color.red, 2, 0.2f);
        announcements.Post("danger", "Civilian in danger: 9s", Color.red, 2, 0.2f);
        yield return null;
        var labels = root.GetComponentsInChildren<TextMeshProUGUI>();
        Assert.That(labels.Length, Is.EqualTo(1));
        Assert.That(labels[0].text, Is.EqualTo("Civilian in danger: 9s"));
        Assert.That(labels[0].font, Is.EqualTo(TMP_Settings.defaultFontAsset));
        Assert.That(labels[0].enableAutoSizing, Is.False);
        Assert.That(labels[0].GetComponentInParent<ScreenEdgeObstacle>(), Is.Not.Null);
        yield return new WaitForSeconds(0.25f);
        Assert.That(root.GetComponentsInChildren<TextMeshProUGUI>(), Is.Empty);
    }

    [UnityTest]
    public IEnumerator UrgentMessagesStayVisibleAndDisableHidesCanvas()
    {
        root = new GameObject("Announcements test");
        var announcements = root.AddComponent<MissionAnnouncements>();
        announcements.Post("down", "Player 1 down!", Color.red, 3);
        for (int i = 0; i < 4; i++) announcements.Post("info" + i, "Information " + i, Color.white);
        yield return null;
        var labels = root.GetComponentsInChildren<TextMeshProUGUI>();
        Assert.That(labels.Length, Is.EqualTo(3));
        Assert.That(labels.Any(l => l.text == "Player 1 down!"), Is.True);
        announcements.enabled = false;
        Assert.That(root.GetComponentsInChildren<TextMeshProUGUI>(), Is.Empty);
        announcements.enabled = true;
        Assert.That(root.GetComponentsInChildren<TextMeshProUGUI>().Length, Is.EqualTo(3));
    }
}
