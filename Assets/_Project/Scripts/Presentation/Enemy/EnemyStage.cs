using System.Collections;
using UnityEngine;

// The seat across the table. It brings enemies in and takes them out.
// Each tier on your TierLadder can have its own enemy prefab (a BotActor).
public class EnemyStage : MonoBehaviour
{
    [Tooltip("Where the enemy sits. Enemies appear here, facing the way this object faces.")]
    [SerializeField] Transform seat;
    [Tooltip("Used for any tier that has no enemy prefab of its own.")]
    [SerializeField] BotActor defaultEnemy;

    BotActor current;

    public BotActor Current => current;

    // A new enemy takes the seat. Anyone already there is removed without ceremony.
    public IEnumerator Spawn(EnemyTier tier)
    {
        if (current != null)
        {
            Destroy(current.gameObject);
            current = null;
        }

        BotActor prefab = (tier != null && tier.enemyPrefab != null) ? tier.enemyPrefab : defaultEnemy;
        if (prefab == null || seat == null) yield break;

        current = Instantiate(prefab, seat.position, seat.rotation, seat);
        yield return current.Enter();
    }

    // The current enemy dies, then is cleared away. The seat stays empty until Spawn.
    public IEnumerator KillCurrent()
    {
        if (current == null) yield break;

        BotActor dying = current;
        current = null;
        yield return dying.Die();
        Destroy(dying.gameObject);
    }

    // The current enemy jump-scares the player. Pass the camera's transform.
    public IEnumerator JumpScare(Transform target)
    {
        if (current != null) yield return current.JumpScare(target);
    }
}