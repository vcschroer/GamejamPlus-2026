using UnityEngine;

public interface IBossMovement
{
    void InitializeMovement();
    void UpdateMovement();
    void ChooseNextFlightTarget();
    Transform GetNearestPlayerTransform();
    PlayerMovement GetNearestPlayer();
    System.Collections.Generic.List<PlayerMovement> GetAlivePlayersList();
    Collider2D FlightAreaCollider { get; }
}