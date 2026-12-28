using System.Collections;
using TMPro;
using UnityEngine;

public class MessageText : MonoBehaviour
{
    [SerializeField] TMP_Text displayText;
    [SerializeField] float fadeInTime = 1f;
    [SerializeField] float holdTime = 2.5f;
    [SerializeField] float fadeOutTime = 1f;

    Coroutine routine;

    void Awake() => displayText.alpha = 0f;

    public void Show(string message)
    {
        if (routine != null) StopCoroutine(routine);
        displayText.text = message;
        routine = StartCoroutine(FadeSequence());
    }

    IEnumerator FadeSequence()
    {
        yield return Fade(0f, 1f, fadeInTime);
        yield return new WaitForSeconds(holdTime);
        yield return Fade(1f, 0f, fadeOutTime);
    }

    IEnumerator Fade(float from, float to, float seconds)
    {
        for (float t = 0f; t < seconds; t += Time.deltaTime)
        {
            displayText.alpha = Mathf.Lerp(from, to, t / seconds);
            yield return null;
        }
        displayText.alpha = to;
    }
}