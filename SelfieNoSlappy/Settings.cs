using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using Dalamud.Game.ClientState.Keys;

namespace PhoneSelfie;

/// <summary>What's set, and kept from one session to the next.</summary>
public sealed class Settings {
    public bool Enabled = true;
    public bool DebugLog;                       // (off by default: nothing logged but errors)
    public bool ShutterSound = true;
    public float ShutterVolume = .4f;
    public bool CancelArmChanges = true;        // undo Customize+ & co's changes on the arm with the phone (drawn as posed)
    public bool StandardWhilePhone = true;      // the game's legacy movement on standard while the phone's out
    public bool LegacyWasOn;                    // (legacy movement switched to standard - to put back)
    public List<ulong> LegacyWasOnOf = new();   // (...whose)
    public Dictionary<ulong, uint> CameraFollowWas = new();   // ("Standard Type Camera Auto-adjustment" on Never while the phone's out - yours, to put back)
    public PhonePose PhoneMe = PhonePose.MeDefault(), PhoneSelfie = PhonePose.SelfieDefault(), PhoneBack = PhonePose.BackDefault(), PhoneSeen = PhonePose.SeenDefault();   // how the phone's held in each mode
    public bool PhoneStick;                    // (the selfie stick out: the phone on its far end, the hand on its grip)
    public float PhoneStickLength = .55f;      // (...this long past arm's reach, metres - the wheel)
    public System.Numerics.Vector2? PhoneBarAt;                 // (the phone's bars moved: their corner, as a share of the screen; null: bottom middle)
    public Dictionary<string, System.Numerics.Vector2> PhoneCamRace = new() { ["Lalafell F"] = new(-0.011f, 0.167f), ["Lalafell M"] = new(-0.011f, 0.167f) };   // (the selfie camera per race / body: right (X), up (Y) - as drawn, times your size)
    public float PhoneCamHeight, PhoneSitDown, PhoneShake = 1f;   // (the back camera's shake as you walk: 0 none)
    public bool PhoneLight = true;                              // (the phone's light while its camera's up - only you see it)
    public float PhoneLightBrightness = 0.1f, PhoneLightRange = 3f, PhoneLightOut = 0f;   // (how bright, how far it reaches (x size), out from the lens toward the face (m, x size))
    public System.Numerics.Vector3 PhoneLightColour = new(1f, 0.95f, 0.88f);   // (its colour - a warm white)                           // (the phone camera brought down while sat - /sit, /groundsit)
    public bool PhoneGrid = true;   // (the last two: from before there were more shapes - read once, into the one below)
    public string PhoneShape = "16:9";          // (the shot's shape - PhoneCaption.cs)
    public float PhoneTextAt = .62f, PhoneTextTall = 1f;   // (the text on the shot: how far down it, how tall its bar - times the text's own)
    public float PhoneCrowdWithin = 8f;        // (the people around, listed on the phone: this near you, metres)
    public bool PhoneCrowdNpc = true, PhoneCrowdPc = true;   // (...NPCs, players)
    public bool PhoneRightHand;                 // the phone in the right hand: every mode's setup mirrored
    public int PhoneAimKey = (int)VirtualKey.SHIFT;   // held in Selfie: the phone stays where it's held, the camera turns its view (down over your body); a tap: back on your face. 0 = not set
    public float PhoneFovStart = .92f, PhoneFovLeast = .4f, PhoneFovMost = 1.35f;
    public System.Numerics.Vector3? PhoneCaseColor = new(1f, 0.74545455f, 0.9884299f);   // the selfie phone: its case's colour (sRGB)
    public float PhoneSize = 1f;
    public bool PhoneHideHand = true;
    public float PhoneCamToward = -0.072f, PhoneCamUp, PhoneCamSide, PhoneSelfieLeft = 190f, PhoneSelfieRight = 170f, PhoneSelfieUp = 84f, PhoneSelfieDown = 82f, PhoneSelfieLowFar = 1f;

    internal static Settings Load(string file, Action<string> say) {
        try {
            if(File.Exists(file)) return JsonSerializer.Deserialize(File.ReadAllText(file), SettingsText.Default.Settings) ?? new();
        } catch(Exception ex) {
            say($"[settings] couldn't be read, starting afresh: {ex.Message}");
            try { File.Copy(file, file + ".unreadable", true); } catch(Exception) { }
        }
        return new();
    }

    internal void Save(string file) {
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        var half = file + ".new";
        File.WriteAllText(half, JsonSerializer.Serialize(this, SettingsText.Default.Settings));
        File.Move(half, file, true);
    }
}

/// <summary>How the settings are written and read: code made as the plugin's built. Left to look through the class by itself, .NET's JSON holds on to it
/// for good, and with it to the whole plugin: each time it was turned off, updated or reloaded, another copy of it stayed in the game's memory.</summary>
[JsonSourceGenerationOptions(IncludeFields = true, WriteIndented = true, NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals)]
[JsonSerializable(typeof(Settings))]
internal sealed partial class SettingsText : JsonSerializerContext;
