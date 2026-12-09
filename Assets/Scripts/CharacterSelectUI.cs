using System;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Character select screen: title on top, descriptions in the middle,
// an optional name box, and one button per character below.
public class CharacterSelectUI : MonoBehaviour
{
    public TMP_Text titleText;
    public TMP_Text descText;
    public Transform buttonContainer;  // parent of the buttons (add a Horizontal Layout Group)
    public Button buttonPrefab;        // reuse the ChoiceButton prefab

    [Tooltip("OPTIONAL. UI > Input Field - TextMeshPro. Used for the leaderboard name.")]
    public TMP_InputField nameInput;
    public Action<Button, CharacterProfile> styleProfileButton;

    // The name typed by the player (cleaned up). Falls back to "Player".
    public string PlayerName
    {
        get
        {
            string n = nameInput != null ? nameInput.text : "";
            if (n == null) n = "";
            n = n.Replace("<", "").Replace(">", "").Trim();
            if (n.Length > 12) n = n.Substring(0, 12);
            return n.Length == 0 ? "Player" : n;
        }
    }

    public void Show(CharacterProfile[] profiles, Action<CharacterProfile> onPicked)
    {
        if (titleText != null) titleText.text = "Choose Your Character";

        if (descText != null)
        {
            var sb = new StringBuilder();
            foreach (var p in profiles) sb.AppendLine(p.Summary()).AppendLine();
            descText.text = sb.ToString().TrimEnd();
        }

        foreach (Transform child in buttonContainer)
        {
            child.gameObject.SetActive(false);
            Destroy(child.gameObject);
        }

        foreach (var p in profiles)
        {
            var profile = p; // avoid closure capturing the loop variable
            var btn = Instantiate(buttonPrefab, buttonContainer);
            if (styleProfileButton != null) styleProfileButton(btn, profile);
            else btn.GetComponentInChildren<TMP_Text>().text = profile.displayName;
            btn.onClick.AddListener(() =>
            {
                gameObject.SetActive(false);
                onPicked(profile);
            });
        }

        gameObject.SetActive(true);
    }
}
