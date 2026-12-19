using UnityEngine;

namespace CartPlus;

internal static class CartUpright
{
    internal static void UprightCart(Vagon cart, Character character)
    {
        if (!CartPlus.Enabled.Value || !CartPlus.UprightCartBeforeAttach.Value || cart == null)
        {
            return;
        }

        Transform cartTransform = cart.transform;
        Vector3 forward = cartTransform.forward;
        forward.y = 0f;
        if (forward.sqrMagnitude < 0.0001f)
        {
            forward = cartTransform.right;
            forward.y = 0f;
        }
        if (forward.sqrMagnitude < 0.0001f && character != null)
        {
            forward = character.transform.forward;
            forward.y = 0f;
        }
        if (forward.sqrMagnitude < 0.0001f)
        {
            forward = Vector3.forward;
        }

        forward.Normalize();
        Quaternion upright = Quaternion.LookRotation(forward, Vector3.up);
        if (Quaternion.Angle(cartTransform.rotation, upright) < 0.1f)
        {
            return;
        }

        Vector3 before = cartTransform.eulerAngles;
        cartTransform.rotation = upright;
        Physics.SyncTransforms();
        CartTeleport.StopCartAndSync(cart);

        CartLog.LogInfo(
            $"[upright] cart={cart.name}#{cart.GetInstanceID()} from={before} to={cartTransform.eulerAngles}"
        );
    }
}
