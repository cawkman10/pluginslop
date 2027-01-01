using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;

namespace GrabbySlappy;

/// <summary>Which settings may be told in the support log and its export. A list of what may, not of what may not: a new setting stays out till it's
/// written here. Only switches, numbers and choices - no key, code, pair, name, folder, address or anything typed, and nothing counted.
/// No game in here: tests/SupportLog holds the list against Settings.cs.</summary>
internal static class SupportSettings {
    internal static readonly string[] May = """
        Enabled InGpose InDuty Key GroupKey HandLockKey ChatMuted DebugLog PerfLog SkipHidden LeadStrangersTest LetGoKey DefHandsOk DefLeashOk DefCarryOk
        DefKissOk DefUndressOk DefDpsOk DefTouchOk DefThrowOk DefFluidsOk PairEmotes ConsentNotifications ConsentSound ShowHandPreview RpHead RpWears
        RpTipsyBody RpTipsyWalk RpScreenDrunk RpScreenHigh RpTab RpScreenCalm RpShare RpBubble RpLoose RpTumble RpPassOut RpScreenOut RpCaffeineBody
        RpScreenCaffeine RpCaffeineLooks RpEarsOn RpEarsAll RpRooms RpWetSkin RpPoolSize RpSaunaWalls RpEars RpFed RpLetIn RpBurnsFor RpTossStays
        RpTossSpent RpRealSmokes RpLollyAt RpPuffs RpPoolEye RpPoolHides RpPoolWalks RpPoolLeft RpCardEye RpCardWalks RpBoardFlat RpRaceSeen RpRaceHead
        RpRaceSize RpRaceLift RpGameHidesHud RpFire RpFireLight RpFireSoft FetchPropsAhead FetchBubble RpBubbleScale RpBubbleOpacity RpIce RpLipAt
        RpSmoke RpLife ShowPosePreview DrawInPicture SurfaceSkin MeasuredSpots UseHands GrabObjects GrabTwist ThumbSpread ThumbLift ThumbTwist
        ThumbHinge ThumbBaseBend MoreArmExamples PenisAdaptiveGrip SnapToSkin WrapFingers ThumbOpen FlipPalm ClickTime CancelArmChanges KeepNpcsInView
        KeybindHuds KeybindNoWeapon OverrideGameKeybinds LeftHandKey RightHandKey PropKey DangleStyle LipsOffsetSet PermaDangle DangleParts DangleNoLeft
        DangleNoRight DangleNpcs CrouchKey LeashGripCurl LeashThumbCurl LeashVanillaTest PreserveEmotion PreserveSign IdleFace
        IdleFaceStrength IdleFaceLinked IdleMouthStrength IdleFaceTongueSide IdleCheekStrength IdleFaceInEmotes IdleFaceCombine IdleFaceMouth
        IdleFaceTongue IdleFaceDrool IdleFaceTongueLift RoomEcho SfxAll SfxReverb SfxRoom SfxDamp SfxWidth SfxPreDelayMs SfxFarReverb SfxMuffle
        SfxFarCutoff SfxPan HideSettingsOverview LastWindowZoom PairListRows PhoneStick PhoneStickLength PhoneCamHeight PhoneSitDown
        PhoneShake PhoneLight PhoneLightBrightness PhoneLightRange PhoneLightOut StatsOn PhoneGrid PhoneTextAt PhoneTextTall PhoneCrowdWithin
        PhoneCrowdNpc PhoneCrowdPc PhoneRightHand PhoneAimKey PhoneFovStart PhoneFovLeast PhoneFovMost PhoneSize PhoneGuideSquare PhoneGuideWide
        PhoneHideHand PhoneCamToward PhoneCamUp PhoneCamSide PhoneSelfieLeft PhoneSelfieRight PhoneSelfieUp PhoneSelfieDown PhoneSelfieLowFar
        PhoneFlipCamera ServerInfoBar ShowStatuses PovHead PovHeadSink PovHeadSize RpSounds SoundVolume SoundDistance SyncEnabled AutoPair
        """.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);

    /// <summary>All of them as they are now, in May's order.</summary>
    internal static object?[] Of(object settings) {
        var values = new object?[May.Length];
        for(var i = 0; i < May.Length; i++) values[i] = ValueOf(settings, May[i]);
        return values;
    }

    /// <summary>What's other in <paramref name="now"/>: "Strength = 0.8 (default 1)".</summary>
    internal static List<string> Changed(object now, object defaults) => Changed(Of(now), Of(defaults), "default");

    internal static List<string> Changed(object?[] now, object?[] was, string called) {
        var changed = new List<string>();
        for(var i = 0; i < May.Length; i++)
            if(!Equals(now[i], was[i])) changed.Add($"{May[i]} = {Text(now[i])} ({called} {Text(was[i])})");
        return changed;
    }

    /// <summary>Null: not there, or not of a kind that's told - whatever the list says.</summary>
    private static object? ValueOf(object settings, string name) =>
        settings.GetType().GetField(name, BindingFlags.Instance | BindingFlags.Public)?.GetValue(settings) is var value && value is bool or int or float or Enum ? value : null;

    private static string Text(object? value) => Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty;
}

/// <summary>What's told of a command: its first word, if it's one of ours. What follows may be a name, or the dev key.</summary>
internal static class CommandWords {
    private static readonly HashSet<string> All = new(CommandTable.FirstWords(), StringComparer.OrdinalIgnoreCase);

    /// <summary>A name as it's looked for: its letters and digits.</summary>
    internal static string NameKey(string name) {
        var key = new System.Text.StringBuilder(name.Length);
        foreach(var c in name) if(char.IsLetterOrDigit(c)) key.Append(char.ToLowerInvariant(c));
        return key.ToString();
    }

    internal static string Known(string args) {
        var word = args.Trim().Split(' ', 2)[0];
        return word.Length == 0 ? "(the window)" : All.TryGetValue(word, out var ours) ? ours : "(something else)";
    }
}
