using UnityEngine;

[RequireComponent(typeof(Animator))]
public class SteppedAnimator : MonoBehaviour
{
    [Range(4, 30)] public float fps = 10f;

    Animator anim;
    float timer;

    void Awake() => anim = GetComponent<Animator>();

    void OnEnable()
    {
        anim.enabled = false; // advance it ourselves
        timer = 0f;
        anim.Update(0f);      // show the first pose
    }

    void OnDisable() => anim.enabled = true;

    void Update()
    {
        timer += Time.deltaTime;
        float step = 1f / fps; //step by fps
        if (timer < step) return;

        float advance = Mathf.Floor(timer / step) * step; //advance
        timer -= advance;
        anim.Update(advance); //update anim with adv ance recursively
    }
}