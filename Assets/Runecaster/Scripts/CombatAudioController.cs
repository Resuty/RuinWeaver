using UnityEngine;
using UnityEngine.Audio;

// The mixer buses and voices are presentation-only. Combat never waits for a clip to finish.
public sealed class CombatAudioController : MonoBehaviour
{
    public RuneQueue queue;
    public BattleResolver resolver;
    public RuneThrowController thrower;
    public TargetSelector selector;
    public Camera outputCamera;
    public AudioSource effects, music;
    public AudioMixerGroup ordinaryBus, matchBus, hitBus, rewardBus, environmentBus, musicBus;
    public AudioClip select, cast, shield, victory, defeat, cardImpact, seat, shieldBreak, heavy, down, air;
    public RuneSoundSet runeSounds;
    [Range(0,1)] public float matchGain = .83f;
    [Header("Balance")]
    [Range(0,1)] public float ordinaryGain = .65f, hitGain = .74f, rewardGain = .76f;
    [Range(0,1)] public float ambienceGain = .13f, duckLevel = .56f, stereoWidth = .52f;
    [Min(.05f)] public float duckHold = .46f;

    public event System.Action<Vector3,float> Accent;
    public int TurnMatches { get; private set; }
    public int LastSemitone { get; private set; }
    public int VolleyHits { get; private set; }
    static readonly int[] Scale = {0,3,5,7,10,12};
    static readonly int[] UpperDegrees = {4,5,5,4,5};
    readonly System.Random variation = new System.Random(83);
    AudioSource[] ordinary, matches, hits, rewards;
    int impactVariant;
    int cascadeMatches, segmentIndex;
    Vector3 lastMatch;
    float musicLevel, duckUntil;
    bool bound;

    void Start()
    {
        ordinary = Voices("Foley", 7, ordinaryBus);
        matches = Voices("Match", 6, matchBus);
        hits = Voices("Strike", 12, hitBus);
        rewards = Voices("Reward", 5, rewardBus);
        music.outputAudioMixerGroup = musicBus;
        musicLevel = music.volume;
        effects.outputAudioMixerGroup = environmentBus;
        effects.clip = air;
        effects.loop = true;
        effects.volume = ambienceGain;
        effects.Play();
        bound = true;
        thrower.StateChanged += StartMusic;
        StartMusic();
        resolver.Presented += Cue;
        foreach (var enemy in resolver.Enemies) enemy.Changed += Health;
        resolver.Player.Changed += Health;
        selector.TargetChanged += Selected;
        thrower.Settled += Settled;
    }

    public void SetUserMute(bool muteMusic,bool muteEffects)
    {
        music.mute=muteMusic;
        effects.mute=muteEffects;
        foreach(var pool in new[]{ordinary,matches,hits,rewards})
            if(pool!=null) foreach(var voice in pool) voice.mute=muteEffects;
    }

    void OnDestroy()
    {
        if (!bound) return;
        if (resolver)
        {
            resolver.Presented -= Cue;
            foreach (var enemy in resolver.Enemies) if (enemy) enemy.Changed -= Health;
            if (resolver.Player) resolver.Player.Changed -= Health;
        }
        if (selector) selector.TargetChanged -= Selected;
        if (thrower)
        {
            thrower.Settled -= Settled;
            thrower.StateChanged -= StartMusic;
        }
    }

    AudioSource[] Voices(string label, int count, AudioMixerGroup group)
    {
        var voices = new AudioSource[count];
        for (int i=0; i<count; i++)
        {
            var child = new GameObject(label + " " + (i+1));
            child.transform.SetParent(transform,false);
            var voice = child.AddComponent<AudioSource>();
            voice.playOnAwake = false;
            voice.outputAudioMixerGroup = group;
            voices[i] = voice;
        }
        return voices;
    }

    // Always set pitch on an idle voice. A saturated bus drops only its newest transient.
    static void Play(AudioSource[] voices, AudioClip clip, float volume, float pitch=1, float pan=0)
    {
        if (!clip) return;
        foreach (var voice in voices)
        {
            if (voice.isPlaying) continue;
            voice.clip = clip;
            voice.volume = Mathf.Clamp01(volume);
            voice.pitch = pitch;
            voice.panStereo = pan;
            voice.Play();
            return;
        }
    }

    float Pan(Vector3 point) => Mathf.Clamp(outputCamera.WorldToViewportPoint(point).x*2-1,-1,1)*stereoWidth;
    float Vary(float width) => 1 + ((float)variation.NextDouble()*2-1)*width;
    void Foley(AudioClip clip, Vector3 point, float gain, float spread=.035f)
        => Play(ordinary,clip,ordinaryGain*gain,Vary(spread),Pan(point));
    void Reward(AudioClip clip,float gain,float pitch=1) => Play(rewards,clip,rewardGain*gain,pitch);
    void Selected(int index) => Play(ordinary,select,.28f*ordinaryGain);
    void Settled(BattleResult result)
    {
        if (result == BattleResult.Victory) Reward(victory,.62f);
        else if (result == BattleResult.Defeat) Reward(defeat,.62f);
    }

    void Health(CombatHealth target,int hpLoss,int shieldLoss)
    {
        var point = target.transform.position;
        if (shieldLoss > 0 && target.Shield == 0) Reward(shieldBreak,.44f);
        else if (shieldLoss != 0) Foley(shield,point,shieldLoss < 0 ? .28f : .19f,.018f);
        if (hpLoss > 0 && target.IsDead && target != resolver.Player)
        {
            Reward(down,.58f);
            Accent?.Invoke(point,.052f);
        }
    }

    void Cue(CombatBeat beat)
    {
        if (!runeSounds) return;
        switch (beat.Kind)
        {
            case CombatCue.Release:
                TurnMatches = cascadeMatches = VolleyHits = 0;
                Foley(cast,beat.Point,.47f);
                break;
            case CombatCue.CardHit: Foley(cardImpact,beat.Point,.49f); break;
            case CombatCue.Seat: Foley(seat,beat.Point,.43f); break;
            case CombatCue.Link:
                TurnMatches++;
                cascadeMatches++;
                lastMatch = beat.Point;
                segmentIndex = 0;
                if (TurnMatches == 2) Reward(runeSounds.lift,.49f);
                if (TurnMatches >= 3)
                {
                    Reward(runeSounds.chord,.60f);
                    Duck();
                    Accent?.Invoke(beat.Point,.034f);
                }
                break;
            case CombatCue.Segment:
                var link = runeSounds.Link(segmentIndex++);
                Play(matches,link,matchGain*.44f,Vary(.012f),Pan(beat.Point));
                break;
            case CombatCue.Charge: Play(matches,runeSounds.charge,matchGain*.44f,1,Pan(beat.Point)); break;
            case CombatCue.Shatter: Play(matches,runeSounds.shatter,matchGain*(.65f+.045f*Mathf.Min(3,TurnMatches)),Vary(.018f),Pan(beat.Point)); break;
            case CombatCue.Volley: VolleyHits=0; Play(matches,runeSounds.gather,matchGain*.36f,1,Pan(beat.Point)); break;
            case CombatCue.Launch: Play(matches,runeSounds.launch,matchGain*.23f,Vary(.028f),Pan(beat.Point)); break;
            case CombatCue.Hit:
                int hit = VolleyHits++;
                int degree = hit < Scale.Length ? hit : UpperDegrees[(hit-Scale.Length)%UpperDegrees.Length];
                LastSemitone = Scale[degree];
                float pan = Pan(beat.Point);
                Play(hits,runeSounds.NextStrike(ref impactVariant),hitGain*.48f,Vary(.018f),pan);
                Play(hits,runeSounds.Note(degree),hitGain*(TurnMatches>=2 ? .42f : .33f),1,pan*.68f);
                break;
            case CombatCue.CascadeEnd:
                if (cascadeMatches == 0) break;
                if (cascadeMatches >= 3) { Reward(runeSounds.crown,.73f); Duck(); }
                else Reward(cascadeMatches==1 ? runeSounds.close : runeSounds.doubleClose,cascadeMatches==1 ? .44f : .58f);
                Accent?.Invoke(lastMatch,cascadeMatches==1 ? .016f : cascadeMatches==2 ? .032f : .057f);
                cascadeMatches=0;
                break;
            case CombatCue.Heavy:
                Foley(heavy,beat.Point,.76f);
                Accent?.Invoke(beat.Point,.061f);
                break;
        }
    }

    void StartMusic()
    {
        if (!thrower.BattleStarted) return;
        thrower.StateChanged -= StartMusic;
        music.Play();
    }

    void Duck() => duckUntil = Time.unscaledTime + duckHold;
    void Update()
    {
        if (!bound) return;
        float target = Time.unscaledTime < duckUntil ? musicLevel*duckLevel : musicLevel;
        music.volume = Mathf.MoveTowards(music.volume,target,Time.unscaledDeltaTime*musicLevel*(target<music.volume ? 1.65f : .42f));
    }
}