using System;

namespace PhoneSelfie;

/// <summary>How the phone's held - one of these for each mode (Selfie, Back, Me), set apart: the arm, the hand, the phone
/// in it, the head and eyes. Seen is the pose sent to pairs during a selfie.</summary>
[Serializable]
public sealed class PhonePose {
    // where it's held: Me - the spot (from the head), brought in / out by Distance; Selfie - out from the face point
    // (HoldUp / HoldForward), as far as the arm reaches stretched as set. Back uses BackOut for the reach.
    public float MeX = 0.133f, MeY = 0.157f, MeZ = 0.301f, Distance = 0.82f;
    public float HoldUp, HoldForward, Reach = 0.29f, ArmStretch = 0.89f, BackOut = 0.35f;
    // "Others see" only: the phone moved this much from where your selfie has it (side: + your left)
    public float ShiftX, ShiftY, ShiftZ;
    // the phone in the hand
    public float PalmOut = 0.069f, Along = 0.026f, Across = 0.015f, Pitch = 5f, Yaw = 18f, Roll = 68f;
    // the hand and arm
    public float HandTilt = 33f, HandRoll = -102f, WristBack = -0.1f, ElbowOut = 2f, ElbowDown = 2f, ElbowBack = 2f;
    public float FingerBend = 3f, ThumbBend = 1.1f, ThumbAcross = -1f, ShoulderShare = 0.3f, ShoulderMost = 31f;
    // the wrist alone: the hand (fingers, phone) turned at the wrist - the arm left exactly where it is
    public float WristBend, WristSide, WristTwist;
    // the upper arm / forearm twisted round its own length - that bone alone (its skin): what's below it stays put
    public float UpperTwist, ForeTwist;
    // the head and eyes
    public bool Look = true, Eyes = true;
    public float ChestShare = 0.12f, NeckShare = 0.5f, LookMost = 93f, EyesUp = -0.05f, EyesForward = -0.05f, EyesMost = 28f;

    // Fingers run diagonally across the back. Counter-roll the case to keep
    // the screen upright, and leave the wrist and forearm free for the IK.
    private static PhonePose Portrait(bool selfie) => new() {
        MeX = .18f, MeY = -.11f, MeZ = .37f, Distance = 1,
        HoldUp = selfie ? .054f : 0, HoldForward = .078f, ArmStretch = .88f, BackOut = .37f,
        PalmOut = .016f, Along = .034f, Across = .005f, Pitch = 0, Yaw = 0, Roll = 38,
        HandTilt = 0, HandRoll = -38, WristBack = 0, ElbowOut = .58f, ElbowDown = 1,
        ElbowBack = .15f, FingerBend = 1, ThumbBend = 1, ThumbAcross = 0,
        ShoulderShare = selfie ? .34f : .38f, ShoulderMost = selfie ? 22 : 34, Look = selfie, Eyes = selfie,
        ChestShare = selfie ? .16f : .07f, NeckShare = selfie ? .49f : .32f, LookMost = selfie ? 58 : 48, EyesUp = .055f,
        EyesForward = .078f, EyesMost = selfie ? 48 : 26
    };
    public static PhonePose SelfieDefault() => Portrait(true);
    public static PhonePose SeenDefault() => Portrait(true);
    public static PhonePose MeDefault() => Portrait(false);
    public static PhonePose BackDefault() => Portrait(false);
}
