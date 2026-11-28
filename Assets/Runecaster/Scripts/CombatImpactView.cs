using System.Collections.Generic;
using Unity.Cinemachine;
using UnityEngine;

public sealed class CombatImpactView : MonoBehaviour
{
    public CombatAudioController cues;
    public CinemachineImpulseSource impulse;
    public Material sparkMaterial;
    [Range(2,16)] public int sparksPerHit = 8;
    [Min(.02f)] public float flashTime = .068f;
    [Range(0,2)] public float shakeGain = .85f;

    readonly Dictionary<CombatHealth,EnemyVisibility> surfaces = new Dictionary<CombatHealth,EnemyVisibility>();
    readonly System.Random spread = new System.Random(19);
    ParticleSystem sparks;

    void Start()
    {
        foreach (var enemy in cues.resolver.Enemies)
            surfaces[enemy] = enemy.GetComponentInChildren<EnemyVisibility>();
        var child = new GameObject("Impact sparks");
        child.transform.SetParent(transform,false);
        sparks = child.AddComponent<ParticleSystem>();
        sparks.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = sparks.main;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 128;
        main.gravityModifier = .54f;
        var emission = sparks.emission;
        emission.enabled = false;
        var shape = sparks.shape;
        shape.enabled = false;
        var size = sparks.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.EaseInOut(0,1,1,0));
        var renderer = child.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = sparkMaterial;
        renderer.renderMode = ParticleSystemRenderMode.Stretch;
        renderer.velocityScale = .047f;
        renderer.lengthScale = 1.5f;
        sparks.Play();
        cues.resolver.Presented += OnBeat;
        cues.resolver.OrbImpact += Flash;
        cues.Accent += Shake;
    }

    void OnDestroy()
    {
        if (!cues) return;
        cues.Accent -= Shake;
        if (!cues.resolver) return;
        cues.resolver.Presented -= OnBeat;
        cues.resolver.OrbImpact -= Flash;
    }

    void Flash(CombatHealth enemy, Color tint)
    {
        if (surfaces.TryGetValue(enemy,out var surface) && surface) surface.Flash(tint,flashTime);
    }

    float Unit() => (float)spread.NextDouble();

    void OnBeat(CombatBeat beat)
    {
        bool shatter = beat.Kind == CombatCue.Shatter;
        bool card = beat.Kind == CombatCue.CardHit;
        if (!shatter && !card && beat.Kind != CombatCue.Hit) return;
        Vector3 axis = shatter ? Vector3.up : card ? Vector3.up*.4f-transform.forward : -beat.Direction;
        axis.Normalize();
        if (card && beat.Direction.magnitude > .45f)
        {
            for (int i=1;i<=8;i++)
            {
                float t=i/9f;
                var bridge=new ParticleSystem.EmitParams { position=beat.Point+beat.Direction*t,
                    velocity=beat.Direction.normalized*.6f, startLifetime=.045f+t*.035f, startSize=.035f,
                    startColor=Color.Lerp(beat.Tint,Color.white,.48f) };
                sparks.Emit(bridge,1);
            }
        }
        Vector3 side = Vector3.Cross(axis, Mathf.Abs(axis.y)>.9f ? Vector3.right : Vector3.up).normalized;
        Vector3 up = Vector3.Cross(axis,side);
        int count = sparksPerHit + (shatter ? 3 + 2*Mathf.Min(3,cues.TurnMatches) : 0);
        for (int i=0; i<count; i++)
        {
            float angle = Unit()*Mathf.PI*2;
            var fan = side*Mathf.Cos(angle) + up*Mathf.Sin(angle);
            var p = new ParticleSystem.EmitParams
            {
                position = beat.Point + axis*.025f,
                velocity = axis*(.45f+Unit()*1.1f) + fan*(.65f+Unit()*1.4f),
                startSize = .024f+.033f*Unit(),
                startLifetime = .07f+.105f*Unit(),
                startColor = Color.Lerp(beat.Tint,Color.white,.45f+.45f*Unit())
            };
            sparks.Emit(p,1);
        }
    }

    void Shake(Vector3 point, float amount)
    {
        impulse.GenerateImpulseAtPositionWithVelocity(point,new Vector3(-.22f,-1f,.1f)*amount*shakeGain);
    }
}