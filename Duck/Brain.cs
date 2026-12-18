using System;
using System.Collections.Generic;
using System.Linq;
using FeistyDuck.Identity;
using FeistyDuck.Tracking;

namespace FeistyDuck.Duck;

/// <summary>
/// Turns face detections into intentions:
///  - is the boss (a registered person) here, or away long enough that the duck goes on GUARD DUTY?
///  - who to glare at (unrecognised people who are looking at the screen) - or, with "Hi stranger", who to greet
///    (strangers and registered friends) and then warn more and more until it finally lets it go,
///  - when an incident starts/ends, and when to lock the PC.
/// </summary>
public sealed class Brain
{
    readonly Random _rng = new();
    readonly object _gate = new();
    FaceSnapshot? _pending;
    FaceBox? _target;
    FaceBox? _ownerFace;
    double _lastSeen = -100, _trackingEnded = -100, _targetSince, _switchAfter = 6, _nextTooClose, _nextWander;
    double _ownerLastSeen;      // starts at 0 = "you were here when the app started"
    bool _lockedThisAbsence;
    /// <summary>People the duck has "let go" (track id -> until when). They can stare in peace for a while.</summary>
    readonly Dictionary<int, double> _forgiven = new();
    /// <summary>How long a let-go person is left alone (they get greeted again after leaving and coming back).</summary>
    public const double ForgiveSeconds = 180;

    // ---- settings (from appsettings.json)
    public bool MirrorCamera { get; set; }
    public double AwaySeconds { get; set; } = 30;
    public bool LockPc { get; set; }
    public double LockAfterSeconds { get; set; } = 120;
    public bool GuardWhileIAmHere { get; set; }
    /// <summary>Greet people looking at the screen (friends by name, strangers as "stranger") - even while you're here.</summary>
    public bool HiStranger { get; set; } = true;
    /// <summary>Seconds since the last keyboard/mouse input (set by the app). Typing = you're here, even if the
    /// camera can't see you - unless a stranger is the one in front of the camera.</summary>
    public Func<double> SecondsSinceInput { get; set; } = () => double.MaxValue;
    /// <summary>Keyboard/mouse input within this many seconds counts as "the boss is here".</summary>
    public const double InputMeansHereSeconds = 20;
    int _strangersInView;
    double _ownerCameraSeen;    // last time the CAMERA recognized an owner (input doesn't count here)
    /// <summary>Is anyone registered? (If not, there's no "boss" and the duck is always on guard.)</summary>
    public bool OwnerRegistered { get; set; }
    /// <summary>While the registration window is open the duck behaves.</summary>
    public bool Paused { get; set; }

    // ---- state
    public int FaceCount { get; private set; }
    public int WatcherCount { get; private set; }
    public int StrangerCount { get; private set; }
    public string? OwnerName { get; private set; }
    /// <summary>A registered owner is in the latest camera frame.</summary>
    public bool OwnerVisibleNow { get; private set; }
    /// <summary>The boss is in view right now.</summary>
    public bool OwnerPresent { get; private set; }
    /// <summary>The boss has been gone for AwaySeconds (or nobody is registered): guard duty.</summary>
    public bool Guarding { get; private set; }
    public double OwnerAwayFor { get; private set; }

    public bool Tracking { get; private set; }
    /// <summary>The current target is a registered friend (greeted by name, never photographed).</summary>
    public bool TargetIsFriend { get; private set; }
    /// <summary>Name of the current target (friends only).</summary>
    public string? TargetName { get; private set; }
    /// <summary>Guard-duty incident (a stranger while guarding): photos allowed.</summary>
    public bool TargetSerious { get; private set; }
    public double TrackingSince { get; private set; }
    public double LookX { get; private set; }
    public double LookY { get; private set; }

    /// <summary>A snooper got caught looking at the screen (one per incident).</summary>
    public event Action? Acquired;
    public event Action<double>? Lost;
    public event Action? TooClose;
    public event Action? GuardStarted;
    public event Action? BossReturned;
    public event Action? LockRequested;

    public void Push(FaceSnapshot s)
    {
        lock (_gate) _pending = s;
    }

    public void Update(double now)
    {
        FaceSnapshot? s;
        lock (_gate)
        {
            s = _pending;
            _pending = null;
        }
        if (s != null) Process(s, now);

        // ---- boss here / away / guard duty / lock
        // Someone is using this PC: that's you (maybe out of the camera's sight, or misrecognised in bad light) -
        // unless a stranger is in view AND the camera hasn't recognised you for AwaySeconds (you left; they're typing).
        bool strangerAtThePc = _strangersInView > 0 && now - _ownerCameraSeen >= AwaySeconds;
        if (OwnerRegistered && !Paused && !strangerAtThePc && SecondsSinceInput() < InputMeansHereSeconds)
            _ownerLastSeen = Math.Max(_ownerLastSeen, now - SecondsSinceInput());
        OwnerPresent = OwnerRegistered && now - _ownerLastSeen < 3;
        OwnerAwayFor = OwnerRegistered ? Math.Max(0, now - _ownerLastSeen) : 0;
        bool guarding = !OwnerRegistered || OwnerAwayFor >= AwaySeconds;
        if (guarding != Guarding)
        {
            Guarding = guarding;
            if (guarding) GuardStarted?.Invoke();
            else
            {
                _lockedThisAbsence = false;
                if (!GuardWhileIAmHere && !(HiStranger && TargetIsFriend)) StopTracking(now, silent: true);
                BossReturned?.Invoke();
            }
        }
        if (OwnerRegistered && LockPc && !_lockedThisAbsence && OwnerAwayFor >= LockAfterSeconds)
        {
            _lockedThisAbsence = true;
            LockRequested?.Invoke();
        }

        // ---- incident bookkeeping
        // Only give up on a snooper after 2.5 s without seeing them (analysis can be slow at long range).
        if (Tracking && now - _lastSeen > 2.5) StopTracking(now, silent: false);

        if (Tracking && _target is FaceBox t)
        {
            (LookX, LookY) = ToLook(t);
            if (t.W > 0.30 && now > _nextTooClose)
            {
                _nextTooClose = now + 15;
                TooClose?.Invoke();
            }
        }
        else if (now > _nextWander)
        {
            // Idle: look around, and keep a calm eye on the boss now and then.
            if (OwnerPresent && _ownerFace is FaceBox o && _rng.NextDouble() < 0.45)
                (LookX, LookY) = ToLook(o);
            else
                (LookX, LookY) = (Rand(-0.9, 0.9), Rand(-0.6, 0.4));
            _nextWander = now + Rand(1.2, 3.5);
        }
    }

    /// <summary>The duck gives up on the current target: they're left alone for <see cref="ForgiveSeconds"/>.</summary>
    public void LetGo(double now)
    {
        if (_target is FaceBox t) _forgiven[t.TrackId] = now + ForgiveSeconds;
        StopTracking(now, silent: true);
    }

    /// <summary>The lock countdown was cancelled (you came back / touched the PC): count as here, allow a later lock.</summary>
    public void LockCancelled(double now)
    {
        _ownerLastSeen = now;
        _lockedThisAbsence = false;
    }

    void StopTracking(double now, bool silent)
    {
        if (!Tracking) return;
        Tracking = false;
        _trackingEnded = now;
        _target = null;
        if (!silent) Lost?.Invoke(now - TrackingSince);
    }

    void Process(FaceSnapshot s, double now)
    {
        var faces = Paused ? new List<FaceBox>() : s.Faces.ToList();
        FaceCount = faces.Count;

        _strangersInView = faces.Count(f => f.Identity == FaceIdentity.Stranger);
        var owner = faces.Where(f => f.Identity == FaceIdentity.Trusted).OrderByDescending(f => f.W).FirstOrDefault();
        OwnerVisibleNow = owner.Identity == FaceIdentity.Trusted;
        if (owner.Identity == FaceIdentity.Trusted)
        {
            _ownerCameraSeen = now;
            _ownerLastSeen = now;
            OwnerName = owner.Name;
            _ownerFace = owner;
        }
        if (Paused) _ownerLastSeen = now; // registering = you're obviously here

        // Who gets the feisty treatment: people LOOKING AT THE SCREEN who aren't an owner, and aren't let go.
        //  - strangers: while on guard duty (or GuardWhileIAmHere), or any time with Hi stranger
        //  - registered friends: only with Hi stranger (greeted by name), never photographed
        WatcherCount = faces.Count(f => f.Watching);
        bool serious = Guarding || GuardWhileIAmHere;
        foreach (var gone in _forgiven.Where(kv => kv.Value < now).Select(kv => kv.Key).ToList()) _forgiven.Remove(gone);
        var targets = faces.Where(f => f.Watching && !_forgiven.ContainsKey(f.TrackId) &&
                                       (f.Identity == FaceIdentity.Stranger && (serious || HiStranger) ||
                                        f.Identity == FaceIdentity.Friend && HiStranger)).ToList();
        StrangerCount = targets.Count;
        if (targets.Count == 0) return;

        if (Tracking && _target is FaceBox current)
        {
            var nearest = targets.MinBy(f => Dist(f, current));
            if (targets.Count > 1 && now - _targetSince > _switchAfter)
            {
                var others = targets.Where(f => !f.Equals(nearest)).ToList();
                _target = others[_rng.Next(others.Count)];
                _targetSince = now;
                _switchAfter = Rand(5, 9);
            }
            else
            {
                _target = nearest;
            }
        }
        else
        {
            _target = targets.MaxBy(f => f.W);
            _targetSince = now;
            _switchAfter = Rand(5, 9);
            Tracking = true;
            SetTargetInfo(serious);
            if (now - _trackingEnded > 2.5)
            {
                TrackingSince = now;
                Acquired?.Invoke();
            }
        }
        SetTargetInfo(serious);
        _lastSeen = now;
    }

    void SetTargetInfo(bool serious)
    {
        if (_target is not FaceBox t) return;
        TargetIsFriend = t.Identity == FaceIdentity.Friend;
        TargetName = TargetIsFriend ? t.Name : null;
        TargetSerious = serious && t.Identity == FaceIdentity.Stranger;
    }

    (double X, double Y) ToLook(FaceBox f)
    {
        // The webcam looks back at you, so a person on YOUR right appears on the image's left.
        double x = MirrorCamera ? f.X - 0.5 : 0.5 - f.X;
        return (Math.Clamp(x * 2.6, -1, 1), Math.Clamp((f.Y - 0.42) * 2.4, -1, 1));
    }

    static double Dist(FaceBox a, FaceBox b) => Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y));

    double Rand(double a, double b) => a + _rng.NextDouble() * (b - a);
}
