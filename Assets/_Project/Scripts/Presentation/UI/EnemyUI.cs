using TMPro;
using UnityEngine;

// Fades in the current opponent's name while the camera is looking at them.
public class EnemyUI : MonoBehaviour
{
    [SerializeField] CameraLook cameraLook;
    [SerializeField] TierLadder ladder;
    [SerializeField] CanvasGroup group;
    [SerializeField] TMP_Text nameText;
    [SerializeField] TMP_Text introText;   // optional
    [SerializeField] float fadeSpeed = 3f;

    void Start()
    {
        group.alpha = 0f;

        // Read once: winning moves the ladder to the next tier,
        // but the bot across the table is still this one.
        EnemyTier tier = ladder.CurrentTier;
        nameText.text = tier.name;
        if (introText != null) introText.text = tier.introLine;
    }

    void Update()
    {
        float target = cameraLook.IsLookingAtOpponent() ? 1f : 0f;
        group.alpha = Mathf.MoveTowards(group.alpha, target, fadeSpeed * Time.deltaTime);
    }
}