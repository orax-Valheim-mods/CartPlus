using UnityEngine;

namespace CartPlus;

internal static class CartLog
{
    private static Vagon _telemetryCart;
    private static float _telemetryUntil;
    private static float _nextTelemetryTime;

    internal static bool HasTelemetry => _telemetryCart != null;

    private static bool IsEnabled => CartPlus.EnableLogs != null && CartPlus.EnableLogs.Value;

    internal static void LogInfo(string message)
    {
        if (IsEnabled)
        {
            CartPlus.Log.LogInfo(message);
        }
    }

    internal static void StartTelemetry(Vagon cart)
    {
        if (!IsEnabled)
        {
            return;
        }

        _telemetryCart = cart;
        _telemetryUntil = Time.time + 3f;
        _nextTelemetryTime = 0f;
    }

    internal static void UpdateTelemetry()
    {
        if (!IsEnabled)
        {
            _telemetryCart = null;
            return;
        }

        if (_telemetryCart == null || Time.time > _telemetryUntil)
        {
            _telemetryCart = null;
            return;
        }

        if (Time.time < _nextTelemetryTime)
        {
            return;
        }

        _nextTelemetryTime = Time.time + 0.25f;
        Player player = Player.m_localPlayer;
        if (player == null)
        {
            return;
        }

        float distance = -1f;
        if (_telemetryCart.m_attachPoint != null)
        {
            Vector3 target = player.transform.position + _telemetryCart.m_attachOffset;
            distance = Vector3.Distance(target, _telemetryCart.m_attachPoint.position);
        }

        Rigidbody cartBody = _telemetryCart.GetComponent<Rigidbody>();
        Rigidbody playerBody = player.GetComponent<Rigidbody>();
        Vector3 cartVelocity = cartBody != null ? cartBody.linearVelocity : Vector3.zero;
        Vector3 playerVelocity = playerBody != null ? playerBody.linearVelocity : Vector3.zero;
        LogInfo(
            $"[telemetry] attached={_telemetryCart.IsAttached()} dist={distance:F2} "
                + $"cartPos={_telemetryCart.transform.position} cartVel={cartVelocity} "
                + $"playerPos={player.transform.position} playerVel={playerVelocity}"
        );
    }

    internal static string DescribeCart(Vagon vagon, Player player)
    {
        if (vagon == null)
        {
            return "none";
        }

        float distance = -1f;
        if (vagon.m_attachPoint != null)
        {
            Vector3 target = player.transform.position + vagon.m_attachOffset;
            distance = Vector3.Distance(target, vagon.m_attachPoint.position);
        }

        return $"{vagon.name}#{vagon.GetInstanceID()} dist={distance:F2} attached={vagon.IsAttached()} inUse={vagon.InUse()}";
    }
}
