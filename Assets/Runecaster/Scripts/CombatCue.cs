using UnityEngine;

public enum CombatCue { Release, CardHit, Seat, Link, Segment, Charge, Shatter, Volley, Launch, Hit, CascadeEnd, Heavy }

public readonly struct CombatBeat
{
    public readonly CombatCue Kind;
    public readonly Vector3 Point, Direction;
    public readonly Color Tint;
    public CombatBeat(CombatCue kind, Vector3 point, Color tint, Vector3 direction)
    {
        Kind = kind;
        Point = point;
        Tint = tint;
        Direction = direction;
    }
}