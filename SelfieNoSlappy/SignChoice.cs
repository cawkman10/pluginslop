namespace PhoneSelfie;

internal static partial class SignTables {
    internal enum Gesture {
        None, Wave, Peace, ThumbsUp, Horns, NumberOne, HighFive, Rock, FistPump, MiddleFinger, Heart, Diamond, Prayer,
        Salute = 18, FingerGuns, Point, Okay, CrossedFingers, ThumbsDown,
        FingerHeart, CallMe, Shush, Thinking, Facepalm, ChefKiss, Beckon, BlowKiss, PinkyPromise,
        CrossedArms, CatPaws, BunnyEars, Watching, Frame, Shrug, Tiny, Money, Gasp, CheekHook,
        // Internal finger keyframes, never picked.
        Hook, Rub, Catch, PinkyHook, ThumbPress, ThumbGuard, ThumbPinned
    }

    /// <summary>The sign that's picked.</summary>
    internal sealed record SignChoice(Gesture Kind = Gesture.None, bool Animate = true, float Height = 0, float Width = 0, float Reach = 0, float Tilt = 0);
}
