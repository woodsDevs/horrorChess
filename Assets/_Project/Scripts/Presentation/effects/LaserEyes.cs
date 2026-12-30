using System.Collections;
using UnityEngine;

// Attach to the Evil Levy prefab. Lasers on capture, shakes on a blunder.
public class LaserEyes : MonoBehaviour
{
    [SerializeField] Transform leftEye;
    [SerializeField] Transform rightEye;
    [SerializeField] Material beamMaterial;
    [SerializeField] float beamWidth = 0.04f;
    [SerializeField] float beamSeconds = 0.4f;
    [SerializeField] float blunderShake = 2f;      // camera shake
    [SerializeField] float enemyShake = 0.05f;     // enemy shake distance
    [SerializeField] float enemyShakeSeconds = 0.6f;
    [SerializeField] Animator animator;
    ChessGame game;
    LineRenderer left, right;
    Coroutine beamRoutine, shakeRoutine;
    Vector3 homePosition;

    void Awake()
    {
        game = FindAnyObjectByType<ChessGame>();
        left = MakeBeam(leftEye);
        right = MakeBeam(rightEye);
    }

    void OnEnable()
    {
        game.PieceCaptured += Shoot;
        game.MoveJudged += OnMoveJudged;
    }

    void OnDisable()
    {
        game.PieceCaptured -= Shoot;
        game.MoveJudged -= OnMoveJudged;
        StopShake();
        left.enabled = right.enabled = false;
    }

    void OnMoveJudged(MoveQuality quality, int loss, string bestMove)
    {
        if (quality != MoveQuality.Blunder) return;
        if (animator != null) animator.SetTrigger("Blunder");

        StopShake();
        shakeRoutine = StartCoroutine(Shake());

        CameraLook look = FindAnyObjectByType<CameraLook>();
        if (look != null) look.Shake(blunderShake, enemyShakeSeconds);
    }

    void Shoot(Vector3 target)
    {
        if (beamRoutine != null) StopCoroutine(beamRoutine);
        beamRoutine = StartCoroutine(Beam(target));
    }

    IEnumerator Shake()
    {
        homePosition = transform.localPosition;

        for (float t = 0f; t < enemyShakeSeconds; t += Time.deltaTime)
        {
            float fade = 1f - t / enemyShakeSeconds;
            transform.localPosition = homePosition + Random.insideUnitSphere * (enemyShake * fade);
            yield return null;
        }

        transform.localPosition = homePosition;
        shakeRoutine = null;
    }

    void StopShake()
    {
        if (shakeRoutine == null) return;

        StopCoroutine(shakeRoutine);
        transform.localPosition = homePosition;
        shakeRoutine = null;
    }

    IEnumerator Beam(Vector3 target)
    {
        left.enabled = right.enabled = true;

        for (float t = 0f; t < beamSeconds; t += Time.deltaTime)
        {
            left.SetPosition(0, leftEye.position);
            left.SetPosition(1, target);
            right.SetPosition(0, rightEye.position);
            right.SetPosition(1, target);
            yield return null;
        }

        left.enabled = right.enabled = false;
    }

    LineRenderer MakeBeam(Transform eye)
    {
        LineRenderer line = new GameObject("LaserBeam").AddComponent<LineRenderer>();
        line.transform.SetParent(eye, false);
        line.sharedMaterial = beamMaterial;
        line.widthMultiplier = beamWidth;
        line.enabled = false;
        return line;
    }
}