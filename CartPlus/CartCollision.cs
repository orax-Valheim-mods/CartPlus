using System.Collections.Generic;
using UnityEngine;

namespace CartPlus;

internal static class CartCollision
{
    private static readonly List<Collider> _ignoredCartColliders = new List<Collider>(32);
    private static Vagon _ignoredCollisionCart;
    private static Collider _ignoredPlayerCollider;

    internal static void IgnorePlayerCartCollisions(Vagon cart, Character character)
    {
        RestoreIgnoredCollisions();
        if (cart == null || character == null)
        {
            return;
        }

        Collider playerCollider = character.GetCollider();
        if (playerCollider == null)
        {
            return;
        }

        _ignoredCartColliders.Clear();
        cart.GetComponentsInChildren(false, _ignoredCartColliders);
        if (_ignoredCartColliders.Count == 0)
        {
            return;
        }

        int ignored = 0;
        for (int i = 0; i < _ignoredCartColliders.Count; i++)
        {
            Collider collider = _ignoredCartColliders[i];
            if (collider != null && collider != playerCollider)
            {
                Physics.IgnoreCollision(playerCollider, collider, ignore: true);
                ignored++;
            }
        }

        CartLog.LogInfo(
            $"[collision] ignore player={playerCollider.name} cart={cart.name} colliders={ignored}/{_ignoredCartColliders.Count}"
        );
        _ignoredCollisionCart = cart;
        _ignoredPlayerCollider = playerCollider;
    }

    internal static void RestoreCollisionsFor(Vagon cart)
    {
        if (_ignoredCollisionCart == cart)
        {
            RestoreIgnoredCollisions();
        }
    }

    internal static void RestoreIgnoredCollisions()
    {
        int restored = 0;
        if (_ignoredPlayerCollider != null && _ignoredCartColliders.Count > 0)
        {
            foreach (Collider collider in _ignoredCartColliders)
            {
                if (collider != null)
                {
                    Physics.IgnoreCollision(_ignoredPlayerCollider, collider, ignore: false);
                    restored++;
                }
            }
        }

        if (_ignoredCollisionCart != null || restored > 0)
        {
            string cartName =
                _ignoredCollisionCart != null ? _ignoredCollisionCart.name : "unknown";
            CartLog.LogInfo($"[collision] restore cart={cartName} colliders={restored}");
        }

        _ignoredCollisionCart = null;
        _ignoredPlayerCollider = null;
        _ignoredCartColliders.Clear();
    }
}
