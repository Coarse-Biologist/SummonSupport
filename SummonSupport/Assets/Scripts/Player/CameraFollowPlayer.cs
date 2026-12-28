using Unity.Cinemachine;
using UnityEngine;

/// <summary>
/// Keeps the camera on the local player, offline and online, including when the player appears after the
/// level starts (online players are spawned by the host once the level has loaded). While the player is in a menu the
/// mouse and stick don't turn it (online, time goes on there).
/// </summary>
public class CameraFollowPlayer : MonoBehaviour
{
    private CinemachineCamera cam;
    private CinemachineInputAxisController look;

    void Start()
    {
        TryGetComponent(out cam);
        TryGetComponent(out look);
    }

    void LateUpdate()
    {
        if (look != null) look.enabled = !PauseGameHandler.paused;
        if (cam == null) return;
        PlayerStats player = PlayerStats.Instance;
        if (player != null && cam.Follow != player.transform) cam.Follow = player.transform;
    }
}
