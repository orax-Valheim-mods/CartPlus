using UnityEngine;

namespace CartPlus;

internal static class CartTeleport
{
    private static readonly Collider[] _penetrationBuffer = new Collider[32];
    private static readonly float[] _lifts = { 0f, 1f, 2f, 4f };

    internal static void TeleportCartToPlayer(Vagon cart, Character character)
    {
        if (cart == null || character == null || cart.m_attachPoint == null)
        {
            return;
        }

        Vector3 from = cart.transform.position;
        Vector3 target = character.transform.TransformPoint(cart.m_attachOffset);
        Vector3 desiredPosition = from + (target - cart.m_attachPoint.position);
        Collider[] cartColliders = cart.GetComponentsInChildren<Collider>();
        int attempts = 0;
        bool found = false;
        Vector3 chosenPosition = desiredPosition;

        for (int i = 0; i < _lifts.Length && !found; i++)
        {
            Vector3 lift = Vector3.up * _lifts[i];
            Vector3 candidate = desiredPosition + lift;
            attempts++;
            if (TryCartPosition(cart, character, cartColliders, candidate))
            {
                chosenPosition = candidate;
                found = true;
                break;
            }

            for (int dir = 0; dir < 8 && !found; dir++)
            {
                float angle = dir * Mathf.PI * 0.25f;
                Vector3 horizontal = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * 2f;
                candidate = desiredPosition + lift + horizontal;
                attempts++;
                if (TryCartPosition(cart, character, cartColliders, candidate))
                {
                    chosenPosition = candidate;
                    found = true;
                }
            }
        }

        if (!found)
        {
            chosenPosition = desiredPosition + Vector3.up * 5f;
            cart.transform.position = chosenPosition;
            Physics.SyncTransforms();
        }

        StopCartAndSync(cart);

        CartLog.LogInfo(
            $"[teleport] cart={cart.name}#{cart.GetInstanceID()} from={from} to={chosenPosition} "
                + $"delta={chosenPosition - from} offset={chosenPosition - desiredPosition} attempts={attempts} "
                + $"clear={found}"
        );
    }

    internal static void StopCartAndSync(Vagon cart)
    {
        foreach (Rigidbody body in cart.GetComponentsInChildren<Rigidbody>())
        {
            if (body == null)
            {
                continue;
            }

            body.linearVelocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
            body.WakeUp();
        }

        ZSyncTransform sync = cart.GetComponent<ZSyncTransform>();
        if (sync != null)
        {
            sync.SyncNow();
        }
    }

    private static bool TryCartPosition(
        Vagon cart,
        Character character,
        Collider[] cartColliders,
        Vector3 candidate
    )
    {
        cart.transform.position = candidate;
        Physics.SyncTransforms();
        return !IsCartPenetratingWorld(cart, character, cartColliders);
    }

    private static bool IsCartPenetratingWorld(
        Vagon cart,
        Character character,
        Collider[] cartColliders
    )
    {
        Transform cartTransform = cart.transform;
        Transform characterTransform = character.transform;
        foreach (Collider cartCollider in cartColliders)
        {
            if (cartCollider == null || !cartCollider.enabled || cartCollider.isTrigger)
            {
                continue;
            }

            Bounds bounds = cartCollider.bounds;
            int hits = Physics.OverlapBoxNonAlloc(
                bounds.center,
                bounds.extents,
                _penetrationBuffer,
                Quaternion.identity,
                ~0,
                QueryTriggerInteraction.Ignore
            );
            for (int i = 0; i < hits; i++)
            {
                Collider other = _penetrationBuffer[i];
                if (
                    other == null
                    || other == cartCollider
                    || other.transform.IsChildOf(cartTransform)
                )
                {
                    continue;
                }

                if (other.transform.IsChildOf(characterTransform))
                {
                    continue;
                }

                if (
                    Physics.ComputePenetration(
                        cartCollider,
                        cartCollider.transform.position,
                        cartCollider.transform.rotation,
                        other,
                        other.transform.position,
                        other.transform.rotation,
                        out Vector3 _,
                        out float distance
                    )
                    && distance > 0.02f
                )
                {
                    return true;
                }
            }
        }

        return false;
    }
}
