using System;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class TrainCarInterior : MonoBehaviour
{
    [Serializable] public struct Seat
    {
        public Vector3 cushion;
        public Vector3 standingPoint;
        public Vector3 facing;
    }
    [Serializable] public struct CollisionSurface
    {
        public Mesh source;
        public Mesh twoSided;
    }
    [SerializeField] private Seat[] seats = Array.Empty<Seat>();
    [SerializeField] private Bounds[] wheelZones = Array.Empty<Bounds>();
    [SerializeField] private CollisionSurface[] collisionSurfaces = Array.Empty<CollisionSurface>();
    [SerializeField] private Bounds cargoFloor;
    public Bounds CargoFloor => cargoFloor;
    public Seat[] Seats => seats;
    public Bounds[] WheelZones => wheelZones;
    public Mesh CollisionMesh(Mesh source)
    {
        foreach (var surface in collisionSurfaces)
            if (surface.source == source && surface.twoSided != null) return surface.twoSided;
        return source;
    }
}
