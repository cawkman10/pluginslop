using System;
using System.Collections.Generic;
using System.Numerics;

namespace PhoneSelfie;

/// <summary>What the signs are: their names and kinds, the fingers' shapes, where the hand goes, the face with them, where each one's put before
/// it's edited. Asks nothing of the game and keeps nothing.</summary>
internal static partial class SignTables {
    internal static readonly string[] GestureNames = ["None", "Wave", "Peace", "Thumbs up", "Horns", "Erm Actually", "High five", "Rock", "Fist pump",
        "Middle finger", "Heart", "Diamond", "Prayer", "", "", "", "", "",
        "Salute", "Finger Guns", "Point", "Okay", "Fingers Crossed", "Thumbs Down",
        "Finger Heart", "Call Me", "Shush", "Thinking", "Facepalm", "", "Beckon", "", "Pinky Promise",
        "Crossed Arms", "Cat Paws", "Bunny Ears", "Keep Watching", "Finger Frame", "Shrug", "Tiny", "Money", "Dramatic Gasp", "Cheek Hook"];
    internal static bool PairedSign(Gesture kind) => kind is Gesture.Heart or Gesture.Diamond or Gesture.Prayer
        or Gesture.CrossedArms or Gesture.CatPaws or Gesture.BunnyEars or Gesture.Frame or Gesture.Shrug;
    internal static bool PhoneGesture(Gesture kind) =>
        (int)kind > 0 && (int)kind < GestureNames.Length && GestureNames[(int)kind].Length != 0 && !PairedSign(kind);
    // (not ready yet: the dev's only - red in the lists)
    internal static bool DevOnlySign(Gesture kind) => kind is Gesture.BlowKiss or Gesture.ChefKiss or Gesture.FingerHeart or Gesture.CrossedArms
        or Gesture.Money or Gesture.HighFive or Gesture.CallMe or Gesture.Thinking;
    internal static Dalamud.Interface.FontAwesomeIcon SignIcon(Gesture kind) => kind switch {
        Gesture.Wave => Dalamud.Interface.FontAwesomeIcon.HandPaper, Gesture.Peace => Dalamud.Interface.FontAwesomeIcon.HandPeace,
        Gesture.ThumbsUp => Dalamud.Interface.FontAwesomeIcon.ThumbsUp, Gesture.Horns => Dalamud.Interface.FontAwesomeIcon.Guitar,
        Gesture.NumberOne => Dalamud.Interface.FontAwesomeIcon.HandPointUp, Gesture.HighFive => Dalamud.Interface.FontAwesomeIcon.Hands,
        Gesture.Rock => Dalamud.Interface.FontAwesomeIcon.HandRock, Gesture.FistPump => Dalamud.Interface.FontAwesomeIcon.FistRaised,
        Gesture.MiddleFinger => Dalamud.Interface.FontAwesomeIcon.HandMiddleFinger, Gesture.Heart => Dalamud.Interface.FontAwesomeIcon.Heart,
        Gesture.Diamond => Dalamud.Interface.FontAwesomeIcon.Gem, Gesture.Prayer => Dalamud.Interface.FontAwesomeIcon.PrayingHands,
        Gesture.Salute => Dalamud.Interface.FontAwesomeIcon.Medal, Gesture.FingerGuns => Dalamud.Interface.FontAwesomeIcon.Crosshairs,
        Gesture.Point => Dalamud.Interface.FontAwesomeIcon.HandPointer, Gesture.Okay => Dalamud.Interface.FontAwesomeIcon.CheckCircle,
        Gesture.CrossedFingers => Dalamud.Interface.FontAwesomeIcon.HandSpock, Gesture.ThumbsDown => Dalamud.Interface.FontAwesomeIcon.ThumbsDown,
        Gesture.FingerHeart => Dalamud.Interface.FontAwesomeIcon.Heart, Gesture.CallMe => Dalamud.Interface.FontAwesomeIcon.Phone,
        Gesture.Shush => Dalamud.Interface.FontAwesomeIcon.VolumeMute, Gesture.Thinking => Dalamud.Interface.FontAwesomeIcon.Lightbulb,
        Gesture.Facepalm => Dalamud.Interface.FontAwesomeIcon.Tired, Gesture.ChefKiss => Dalamud.Interface.FontAwesomeIcon.Utensils,
        Gesture.Beckon => Dalamud.Interface.FontAwesomeIcon.HandPointLeft, Gesture.BlowKiss => Dalamud.Interface.FontAwesomeIcon.KissWinkHeart,
        Gesture.PinkyPromise => Dalamud.Interface.FontAwesomeIcon.Handshake, Gesture.CrossedArms => Dalamud.Interface.FontAwesomeIcon.Times,
        Gesture.CatPaws => Dalamud.Interface.FontAwesomeIcon.Paw, Gesture.BunnyEars => Dalamud.Interface.FontAwesomeIcon.Carrot,
        Gesture.Watching => Dalamud.Interface.FontAwesomeIcon.Eye, Gesture.Frame => Dalamud.Interface.FontAwesomeIcon.Crop,
        Gesture.Shrug => Dalamud.Interface.FontAwesomeIcon.QuestionCircle, Gesture.Tiny => Dalamud.Interface.FontAwesomeIcon.CompressArrowsAlt,
        Gesture.Money => Dalamud.Interface.FontAwesomeIcon.MoneyBillWave, Gesture.Gasp => Dalamud.Interface.FontAwesomeIcon.Surprise,
        Gesture.CheekHook => Dalamud.Interface.FontAwesomeIcon.GrinTongue, _ => Dalamud.Interface.FontAwesomeIcon.HandPaper
    };

    // Finger directions in the palm frame measured on the supplied Miqo'te
    // hand. Each angle is absolute, so the two-joint game hand and optional
    // third finger joints share the same knuckle and middle segment pose.
    internal static float[] GestureShape(Gesture kind, int side) {
        var shape = new float[14 * 6];
        void Joint(int j, Vector3 dir, Vector3 across) {
            dir = Vector3.Normalize(dir);
            across = Vector3.Normalize(across - dir * Vector3.Dot(across, dir));
            var i = j * 6;
            shape[i] = dir.X; shape[i+1] = dir.Y; shape[i+2] = dir.Z;
            shape[i+3] = across.X; shape[i+4] = across.Y; shape[i+5] = across.Z;
        }
        void Finger(int start, float spread, float knuckle, float middle, float tip) {
            var a = spread * MathF.PI / 180;
            var ray = new Vector3(MathF.Cos(a), 0, MathF.Sin(a));
            var across = new Vector3(ray.Z, 0, -ray.X);
            Vector3 Curl(float degrees) {
                var b = degrees * MathF.PI / 180;
                return MathF.Cos(b) * ray + MathF.Sin(b) * Vector3.UnitY;
            }
            Joint(start, Curl(knuckle), across);
            Joint(start + 1, Curl(middle), across);
            Joint(start + 2, Curl(tip), across);
        }
        // The stock mesh only weights A and B. Close the fist with those
        // joints alone, converging the knuckles slightly across the palm.
        void Fold(int start, float curl, float inward, float fold) {
            Vector3 Way(float degrees, float spread = 0) {
                var rad = degrees * MathF.PI / 180;
                return new(MathF.Cos(rad), MathF.Sin(rad), MathF.Sin(spread * MathF.PI / 180));
            }
            Joint(start, Way(curl, inward), -Vector3.UnitZ);
            Joint(start + 1, Way(fold), -Vector3.UnitZ);
            Joint(start + 2, Way(fold + 26), -Vector3.UnitZ);
        }
        Fold(2, 81, 7, 191);
        Fold(5, 85, 2.5f, 192);
        Fold(8, 89, -4, 194);
        Fold(11, 92, -9, 198);
        var thumb = new Vector3(.69f, .69f, .24f);
        var end = new Vector3(.31f, .09f, .95f);
        void Open(float spread, float curl) {
            Finger(2, 4 - 15 * spread, curl, curl + 3, curl + 5);
            Finger(5, 1 - 3 * spread, curl + 1, curl + 4, curl + 6);
            Finger(8, -2 + 10 * spread, curl + 3, curl + 8, curl + 10);
            Finger(11, -5 + 23 * spread, curl + 5, curl + 10, curl + 14);
            thumb = new(.89f,.15f,-.21f-.58f*spread);
            end = new(.95f,.06f,-.1f-.4f*spread);
        }
        switch(kind) {
            case Gesture.Salute: Open(0, -3); break;
            case Gesture.FingerGuns:
            case Gesture.Frame:
                Finger(2, 0, 0, 1, 2);
                if(kind == Gesture.FingerGuns) Finger(5, -2, 1, 3, 5);
                thumb = new(.18f,.12f,-.98f); end = new(.06f,.01f,-1); break;
            case Gesture.Point:
            case Gesture.Shush:
                Finger(2, 0, 0, 1, 3);
                if(kind == Gesture.Shush) {
                    Finger(5, 3, 59, 146, 164);
                    Finger(8, 3, 68, 153, 170);
                    Finger(11, 6, 74, 160, 178);
                    thumb = new(.79f,.58f,.16f); end = new(.28f,.22f,.93f);
                }
                break;
            case Gesture.Okay:
                // Present the ring edge-on to the palm, fanning the other three fingers away.
                Finger(2, 0, 40, 123, 142);
                Finger(5, 5, -6, 0, 4); Finger(8, 16, -4, 3, 7); Finger(11, 30, 0, 8, 12);
                Joint(0, new(.74f,.65f,.04f), new(.05f,0,-1));
                Joint(1, new(.99f,.14f,.08f), new(.05f,0,-1));
                return shape;
            case Gesture.CrossedFingers:
                Finger(2, 14, 11, 6, 3); Finger(5, -15, -12, 0, 5); break;
            case Gesture.ThumbsDown:
                thumb = new(.19f,.19f,-.97f); end = new(.08f,.03f,-1); break;
            case Gesture.FingerHeart:
                Finger(2, -29, 66, 59, 65);
                thumb = new(.97f,.25f,.04f); end = new(.86f,.02f,.57f); break;
            case Gesture.CallMe:
                Finger(11, 50, 42, 56, 62); thumb = new(.26f,.09f,-1); end = new(.21f,0,-1); break;
            case Gesture.CheekHook:
                Finger(2, 0, 18, 78, 105);
                Finger(5, 5, 56, 144, 164); Finger(8, 6, 63, 154, 172); Finger(11, 8, 70, 161, 181);
                thumb = new(.8f,.49f,-.3f); end = new(.89f,.43f,.12f); break;
            case Gesture.Thinking:
                Finger(2, -7, 7, 21, 33); thumb = new(.48f,.33f,-.87f); end = new(.53f,.12f,-.84f); break;
            case Gesture.Facepalm: Open(.38f, 7); break;
            case Gesture.Gasp: Open(.08f, 8); break;
            case Gesture.Shrug: Open(.47f, 9); break;
            case Gesture.CrossedArms: Open(.18f, 14); break;
            case Gesture.BlowKiss: Open(.09f, 3); break;
            case Gesture.Catch: Open(.26f, 35); thumb = new(.6f,.68f,-.29f); break;
            case Gesture.ChefKiss:
                Finger(2, 2, 39, 93, 110); Finger(5, -7, 42, 99, 116);
                Finger(8, -18, 46, 99, 120); Finger(11, -29, 48, 105, 121);
                thumb = new(.77f,.61f,.19f); end = new(.93f,.27f,.26f); break;
            case Gesture.Beckon: Finger(2, 0, 12, 38, 50); break;
            case Gesture.Hook: Finger(2, 0, 62, 155, 181); break;
            case Gesture.PinkyPromise: Finger(11, 12, 4, 8, 12); break;
            case Gesture.PinkyHook: Finger(11, 17, 15, 103, 134); break;
            case Gesture.ThumbGuard:
            case Gesture.ThumbPress:
            case Gesture.ThumbPinned:
                // Grip the other hand with the curled fingers. Keep the nail roll
                // consistent across all three keys, including the horizontal pin.
                for(int j = 2; j < 14; j += 3) Finger(j, 0, 58, 153, 182);
                var (baseDir, tipDir) = kind switch {
                    Gesture.ThumbGuard => (new Vector3(.69f,.18f,-.73f), new Vector3(.49f,.12f,-.86f)),
                    Gesture.ThumbPress => (new Vector3(.69f,.46f,-.56f), new Vector3(.37f,.85f,.37f)),
                    _ => (new Vector3(.89f,.45f,-.09f), new Vector3(.96f,.25f,.12f))
                };
                Joint(0,baseDir,new(-.57f,.18f,-.82f));
                Joint(1,tipDir,new(-.57f,.18f,-.82f));
                return shape;
            case Gesture.CatPaws: Open(.12f, 38);
                for(int j=2;j<=11;j+=3) Finger(j, 2-j*.5f, 38+j, 126+j, 153+j);
                thumb = new(.75f,.61f,.22f); end = new(.77f,.1f,.64f); break;
            case Gesture.BunnyEars:
                Finger(2,-13,0,4,7); Finger(5,10,1,6,9); break;
            case Gesture.Watching:
                Finger(2,-9,0,0,1); Finger(5,9,0,0,1); break;
            case Gesture.Tiny:
                Finger(2,-3,31,104,121);
                thumb = new(.78f,.62f,.02f); end = new(.98f,.15f,.03f); break;
            case Gesture.Money:
            case Gesture.Rub:
                Finger(2, 1, 32, 63, 85); Finger(5,-3,39,74,96);
                thumb = kind == Gesture.Rub ? new(.72f,.68f,.18f) : new(.86f,.48f,.06f);
                end = kind == Gesture.Rub ? new(.47f,-.05f,.88f) : new(.92f,.04f,.39f); break;
            case Gesture.Wave:
            case Gesture.HighFive:
                var spread = kind == Gesture.Wave ? .65f : 1f;
                Finger(2, -13 * spread, 3, 6, 9);
                Finger(5, -2 * spread, 1, 4, 6);
                Finger(8, 9 * spread, 4, 8, 12);
                Finger(11, 24 * spread, 8, 14, 19);
                thumb = new(.69f, .21f, -.7f);
                end = new(.79f, .06f, -.61f);
                break;
            case Gesture.Peace:
                Finger(2, -16, 1, 4, 6);
                Finger(5, 14, 0, 3, 7);
                thumb = new(.67f, .65f, .39f);
                break;
            case Gesture.Horns:
                Finger(2, -11, 1, 5, 9);
                Finger(11, 22, 4, 7, 11);
                break;
            case Gesture.NumberOne:
                Finger(2, -5, 0, 2, 5);
                break;
            case Gesture.Rock:
                Finger(11, 32, 4, 8, 13);
                thumb = new(.29f, .14f, -.95f);
                end = new(.24f, .03f, -.97f);
                break;
            case Gesture.ThumbsUp:
                thumb = new(.30f, .24f, -.93f);
                end = new(.12f, .03f, -.99f);
                break;
            case Gesture.MiddleFinger:
                // Leave the two knuckles beside the middle finger raised
                // while folding the fingertips back against the palm.
                Finger(2, -2, 72, 194, 217);
                Finger(5, -1, -4, 1, 6);
                Finger(8, 2, 74, 198, 219);
                Finger(11, 4, 87, 201, 220);
                thumb = new(.72f, .69f, .08f);
                end = new(.39f, .06f, .92f);
                break;
            case Gesture.Heart:
                Finger(2, 0, 43, 114, 132);
                Finger(5, 0, 45, 119, 134);
                Finger(8, 0, 48, 119, 136);
                Finger(11, 0, 49, 116, 137);
                Joint(0, new(.06f, .96f, .08f), -Vector3.UnitZ);
                Joint(1, new(.02f, .98f, .12f), -Vector3.UnitZ);
                return shape;
            case Gesture.Diamond:
                Finger(2, -3, 1, 3, 7);
                Finger(5, 5, 4, 9, 12);
                Finger(8, 13, 7, 12, 16);
                Finger(11, 22, 10, 15, 20);
                thumb = new(.14f, .12f, -.985f);
                end = new(.12f, .04f, -1);
                break;
            case Gesture.Prayer:
                // The palms slope from the thumb pad to the little finger.
                // Counter the wrist tilt so the finger pads lie flat together.
                Finger(2, 6, -3.25f, -16.25f, -16.25f);
                Finger(5, 2, -6.5f, -16, -16);
                Finger(8, -3.5f, -8.5f, -12.25f, -12.25f);
                Finger(11, -9.5f, -6, -13, -13);
                Joint(0, new(.96f, -.119f, -.22f), new(-.35f, -.28f, -.92f));
                Joint(1, new(.99f, -.134f, -.08f), new(-.35f, -.28f, -.92f));
                return shape;
        }
        // Rolling a thumb into opposition turns its nail toward the camera.
        var thumbAcross = thumb.Z < 0 ? new Vector3(-.84f, -.47f, -.42f) : new Vector3(.27f, .28f, -.92f);
        Joint(0, thumb, thumbAcross);
        Joint(1, end, thumbAcross);
        return shape;
    }

    // Targets are wrist offsets from the animated shoulder as fractions of
    // arm reach. +X goes out from the body on either side. +Z goes forward.
    internal readonly record struct SignTarget(Vector3 Offset, float Tilt, float Turn, float Pitch, float Travel = 0);
    internal static SignTarget GestureTarget(SignChoice s, float time) {
        // Short gestures separated by a quiet hold. The hand drifts only
        // a few millimetres between them. The chest supplies the larger motion.
        float Phrase(float cycle, float duration, float turns) {
            var t = time % cycle / duration;
            if(!s.Animate || t >= 1) return 0;
            var envelope = MathF.Sin(t * MathF.PI);
            return envelope * envelope * MathF.Sin(t * MathF.Tau * turns);
        }
        var wave = Phrase(5.8f, 2.45f, 2.15f);
        var sway = s.Animate ? .65f * MathF.Sin(time * 1.18f) + .35f * MathF.Sin(time * 1.93f) : 0f;
        var pump = Phrase(6.7f, 1.85f, 1.28f);
        if(s.Kind >= Gesture.Salute) return SocialTarget(s, time, sway);
        if(PairedSign(s.Kind)) {
            // Half-width in palm lengths, relative to the same chest centre
            // on both sides. A tilt rotates the whole sign around the X axis.
            SignTarget pair = s.Kind switch {
                Gesture.Heart => new(new(1.325f, -.11f, .65f), -30, -90, 0),
                Gesture.Diamond => new(new(1.395f, -.15f, .68f), -33.5f, 0, 0),
                Gesture.Prayer => new(new(.497f, -.18f, .54f), -16.5f, -99.5f, 0),
                _ => default
            };
            var half = pair.Offset.X + s.Width / 100f;
            var y = pair.Offset.Y + s.Height * .01f + .006f * sway;
            var z = Math.Clamp(pair.Offset.Z + s.Reach * .01f, .44f, .86f);
            // Stay inside the reach of both arms even with the sign raised.
            z = MathF.Min(z, MathF.Sqrt(.84f * .84f - y * y));
            return new(new(half, y, z), pair.Tilt, pair.Turn, Math.Clamp(s.Tilt, -35f, 35f));
        }
        SignTarget t = s.Kind switch {
            Gesture.Wave => new(new(.29f + .025f * wave, .27f, .32f), -9 + 12 * wave, -9, 3),
            Gesture.Peace => new(new(.115f, .18f, .38f), -10 + 1.4f * sway, -12, 4),
            Gesture.ThumbsUp => new(new(.11f, .045f, .72f), 1, -88, 78),
            Gesture.Horns => new(new(.24f, .39f, .34f), -12 + 1.8f * sway, -6, 5),
            Gesture.NumberOne => new(new(.26f, .24f, .38f), -7 + 1.5f * sway, -25, 4),
            Gesture.HighFive => new(new(.35f, .51f, .52f + .008f * sway), 4, -10, 5),
            Gesture.Rock => new(new(.22f, .105f, .43f), -20 + 6 * Phrase(5.1f, 2.1f, 1.8f), -20, 7),
            Gesture.FistPump => new(new(.28f, .50f + .11f * pump, .29f), -12, -43, 4),
            Gesture.MiddleFinger => new(new(.045f, .08f, .55f), -7 + .85f * sway, 173, 13 + 1.5f * sway),
            _ => default
        };
        var v = t.Offset + new Vector3(s.Width, s.Height, s.Reach) * .01f;
        v.X = MathF.Max(-.06f, v.X);
        v.Y += .006f * sway;
        v.Z = MathF.Max(.19f, v.Z);
        if(v.LengthSquared() > .96f * .96f) v = Vector3.Normalize(v) * .96f;
        return new(v, t.Tilt + s.Tilt, t.Turn, t.Pitch);
    }

    internal static float[]? AccentShape(Gesture kind, int side) => kind switch
    {
        Gesture.Beckon => GestureShape(Gesture.Hook, side),
        Gesture.Money => GestureShape(Gesture.Rub, side),
        Gesture.ChefKiss or Gesture.CatPaws => GestureShape(Gesture.Wave, side),
        Gesture.Catch => GestureShape(Gesture.Salute, side),
        _ => null
    };

    internal static SignTarget SocialTarget(SignChoice s, float time, float sway)
    {
        float Beat(float period, float rise, float hold, float fall)
        {
            if (!s.Animate) return 0;
            var t = time % period;
            return SmoothStep(Math.Clamp((t - .85f) / rise, 0, 1)) *
                (1 - SmoothStep(Math.Clamp((t - .85f - rise - hold) / fall, 0, 1)));
        }
        var snap = Beat(3.8f, .14f, .07f, .45f);
        var extend = Beat(5.1f, .72f, 1.05f, .94f);
        var rub = s.Animate ? .5f - .5f * MathF.Cos(10 * time) : 0f;
        // Wrist positions from shoulder in arm lengths. The face contacts
        // below use the lips as origin and palm lengths as the unit.
        SignTarget t = s.Kind switch
        {
            Gesture.FingerGuns => new(new(.02f, -.06f + .05f * snap, .8f - .06f * snap), -6, -90, 76 - 23 * snap),
            Gesture.Point => new(new(-.05f, -.04f, .92f), 0, -62, 86),
            Gesture.Okay => new(new(.21f, .17f, .41f), -9 + 2 * sway, -70, 5),
            Gesture.CrossedFingers => new(new(.09f, .12f, .46f), -7, -11, 6),
            Gesture.ThumbsDown => new(new(.06f, -.08f - .04f * snap, .76f), 0, 90, 80 + 3 * sway),
            Gesture.FingerHeart => new(new(.04f, .13f, .54f), -13 + 3 * sway, 8, -12),
            Gesture.Beckon => new(new(.13f, .04f, .64f), -8, -171, 20 - 10 * rub, rub),
            Gesture.PinkyPromise => new(new(.08f, .08f, .58f), 7, -154, 12),
            Gesture.CrossedArms => new(new(-.47f, -.27f, .32f), -87, -180, 0),
            Gesture.CatPaws => new(new(.018f, .11f + .03f * sway, .49f), -10, 0, 46 + 8 * sway, .15f + .13f * sway),
            Gesture.BunnyEars => new(new(-.08f, .64f + .02f * sway, .22f), -10 + 3 * sway, 1, 4),
            Gesture.Shrug => new(new(.61f, .02f + .06f * sway, .26f), 62, -90, 15),
            Gesture.Tiny => new(new(.11f, .19f, .44f), 15, -88, 5),
            Gesture.Money => new(new(.1f, .02f, .55f), -23, -117, 21, rub),
            Gesture.Salute => new(new(.9f, .98f, -.14f), -57, -94, -4),
            Gesture.CallMe => new(new(1.15f, .39f, -1.08f), -35, -116, 17),
            Gesture.Shush => new(new(0, .13f, .10f), -8, -99, -6),
            Gesture.Thinking => new(new(.24f, -.31f, .035f), -52, -128, -12),
            Gesture.CheekHook => new(new(.32f, 0, 0), -11, -140, 11, s.Animate ? .32f + .68f * extend : .88f),
            Gesture.Facepalm => new(new(.05f, .48f, .3f), -10, 180, -8),
            Gesture.ChefKiss => new(new(.10f + .84f * extend, .08f + .59f * extend, .23f + 2.35f * extend), -8 + 30 * extend, 180 - 100 * extend, -28 + 38 * extend, extend),
            Gesture.BlowKiss => new(new(.08f + .48f * extend, .06f, .22f + 3.9f * extend), -9, 180, -13 + 79 * extend, extend),
            Gesture.Watching => new(new(.2f, .56f, .48f + 4.1f * extend), -8, -85, -24 + 90 * extend, extend),
            Gesture.Frame => new(new(1.24f, 0, 1.91f), 0, 0, 3),
            Gesture.Gasp => new(new(.14f, .06f, .28f), -39, 180, -14),
            _ => default
        };
        return t with { Offset = t.Offset + new Vector3(s.Width, s.Height, s.Reach) * .01f, Tilt = t.Tilt + s.Tilt };
    }

    internal static bool AtFace(Gesture g) => g is Gesture.Salute or Gesture.CallMe or Gesture.Shush or Gesture.Thinking
        or Gesture.Facepalm or Gesture.ChefKiss or Gesture.BlowKiss or Gesture.Watching or Gesture.Frame or Gesture.Gasp or Gesture.CheekHook;

    // Keep the elbow below the raised fist and let the forearm carry the
    // inward tilt. Other signs keep their usual space beside the torso.
    internal static Vector3 SignElbowPole(Gesture kind, float outward) {
        switch(kind) {
            case Gesture.Salute: return new(1.65f * outward, -.12f, -.28f);
            case Gesture.CallMe: return new(.68f * outward, -1, -.45f);
            case Gesture.Shush:
            case Gesture.CheekHook: return new(.19f * outward, -1, .32f);
            case Gesture.Thinking: return new(.62f * outward, -1, .39f);
            case Gesture.BunnyEars: return new(.25f * outward, -1, -.08f);
            case Gesture.Shrug: return new(.33f * outward, -1, .45f);
            case Gesture.Frame: return new(.48f * outward, -.7f, -1.22f);
            case Gesture.Watching:
            case Gesture.BlowKiss:
            case Gesture.ChefKiss: return new(.39f * outward, -1, .56f);
        }
        var width = kind == Gesture.MiddleFinger ? .24f : PairedSign(kind) ? 1f : .6f;
        return new(outward * width, -1, .14f);
    }

    // Rotate the collarbone in the chest frame. Keep the requested wrist
    // position fixed while solving from the new shoulder socket.
    internal static Quaternion SignShoulder(float height, float forward, float outward, bool paired) =>
        Ape.Posing.ArmPlacer.Collar(outward * Vector3.UnitX, height, forward, liftDegrees: 31, forwardDegrees: 10, leadDegrees: paired ? 6 : 0);

    // ---- put by hand

    internal static string SignEditKey(Gesture kind, int side, bool phone = false) => (phone ? "phone:" : "") + $"{(int)kind}:{side}";

    // Where each sign's hands are put before you edit them yourself: an edit of its own for each sign and hand ("sign:side",
    // the phone's free hand: "phone:sign:side") - a move, a turn, the elbow's pull, as SignEdit.cs keeps them. Your own edit
    // (Settings.SignEdits) goes in place of it; Reset position takes yours away again.
    internal static readonly Dictionary<string, float[]> SignEditDefaults = new() {
        ["1:0"] = [0.0031f, -0.0015f, 0.0005f, 0f, 0f, 0f, 1f, -0.0108f, -0.0424f, 0.0067f],
        ["1:1"] = [-0.0031f, -0.0015f, 0.0005f, 0f, 0f, 0f, 1f, 0.0108f, -0.0424f, 0.0067f],
        ["2:0"] = [0.0061f, 0.0001f, 0.0006f, 0f, 0f, 0f, 1f, -0.0463f, -0.0106f, -0.0047f],
        ["2:1"] = [-0.0061f, 0.0001f, 0.0006f, 0f, 0f, 0f, 1f, 0.0463f, -0.0106f, -0.0047f],
        ["3:0"] = [0.0067f, 0.0014f, 0.0005f, 0f, 0f, 0f, 1f, 0.0174f, -0.0212f, 0.0077f],
        ["3:1"] = [-0.0067f, 0.0014f, 0.0005f, 0f, 0f, 0f, 1f, -0.0174f, -0.0212f, 0.0077f],
        ["4:0"] = [0.0061f, -0.0031f, 0.0009f, 0f, 0f, 0f, 1f, 0f, 0f, 0f],
        ["4:1"] = [-0.0061f, -0.0031f, 0.0009f, 0f, 0f, 0f, 1f, 0f, 0f, 0f],
        ["5:0"] = [-0.0015f, -0.0031f, -0.0001f, 0f, 0f, 0f, 1f, 0.0045f, -0.0044f, 0.0018f],
        ["5:1"] = [0.0015f, -0.0031f, -0.0001f, 0f, 0f, 0f, 1f, -0.0045f, -0.0044f, 0.0018f],
        ["6:0"] = [-0.053f, -0.3815f, -0.099f, 0f, 0f, 0f, 1f, 0f, 0f, 0f],
        ["6:1"] = [0.053f, -0.3815f, -0.099f, 0f, 0f, 0f, 1f, 0f, 0f, 0f],
        ["7:0"] = [0.0131f, -0.0401f, 0.0292f, 0.068f, 0.0087f, -0.4014f, 0.9133f, 0.0144f, 0.0052f, 0.001f],
        ["7:1"] = [-0.0131f, -0.0401f, 0.0292f, 0.068f, -0.0087f, 0.4014f, 0.9133f, -0.0144f, 0.0052f, 0.001f],
        ["9:0"] = [0.0344f, 0.0008f, -0.0073f, -0.0995f, 0.0149f, -0.0003f, 0.9949f, 0.0186f, 0.005f, 0.0006f],
        ["9:1"] = [-0.0344f, 0.0008f, -0.0073f, -0.0995f, -0.0149f, 0.0003f, 0.9949f, -0.0186f, 0.005f, 0.0006f],
        ["15:1"] = [0f, 0f, 0f, 0.0374f, 0.2294f, -0.175f, 0.9567f, -0.1979f, 0.2294f, 0.0301f],
        ["16:1"] = [0f, 0f, 0f, 0f, 0f, 0f, 1f, -0.5132f, -0.2481f, 0.7237f],
        ["17:0"] = [-0.0001f, -0.0097f, -0.0428f, 0.2001f, -0.0232f, 0.0614f, 0.9776f, 0.3771f, 0.4128f, 0.1126f],
        ["17:1"] = [0.0001f, -0.0097f, -0.0428f, 0.2001f, 0.0232f, -0.0614f, 0.9776f, -0.3771f, 0.4128f, 0.1126f],
        ["18:0"] = [-0.0699f, 0.0292f, 0.1426f, 0.045f, 0.243f, 0.0035f, 0.969f, -0.0298f, -0.8431f, -0.1429f],
        ["18:1"] = [0.0699f, 0.0292f, 0.1426f, 0.045f, -0.243f, -0.0035f, 0.969f, 0.0298f, -0.8431f, -0.1429f],
        ["19:0"] = [0.0486f, 0.0338f, 0.0636f, 0.1745f, -0.0262f, -0.0444f, 0.9833f, -0.0182f, -0.046f, 0.0013f],
        ["19:1"] = [-0.0486f, 0.0338f, 0.0636f, 0.1745f, 0.0262f, 0.0444f, 0.9833f, 0.0182f, -0.046f, 0.0013f],
        ["20:1"] = [-0.1028f, 0.1867f, 0.1137f, 0f, 0f, 0f, 1f, 0f, 0f, 0f],
        ["21:0"] = [-0.0793f, -0.1259f, -0.0459f, 0f, 0f, 0f, 1f, -0.1634f, 0.0098f, -0.0528f],
        ["21:1"] = [0.0793f, -0.1259f, -0.0459f, 0f, 0f, 0f, 1f, 0.1634f, 0.0098f, -0.0528f],
        ["23:0"] = [-0.1155f, 0.1139f, -0.1422f, 0.1303f, -0.1175f, -0.1094f, 0.9784f, 0.4659f, 0.395f, -0.0023f],
        ["23:1"] = [0.1155f, 0.1139f, -0.1422f, 0.1303f, 0.1175f, 0.1094f, 0.9784f, -0.4659f, 0.395f, -0.0023f],
        ["26:0"] = [-0.0145f, 0.0422f, 0.0369f, 0f, 0f, 0f, 1f, 0.3261f, 0.3406f, 0.012f],
        ["26:1"] = [0.0145f, 0.0422f, 0.0369f, 0f, 0f, 0f, 1f, -0.3261f, 0.3406f, 0.012f],
        ["28:0"] = [0.0183f, -0.0554f, 0.0666f, -0.0002f, -0.0101f, 0.133f, 0.9911f, 0.1893f, 0.0561f, 0.082f],
        ["28:1"] = [-0.0087f, -0.0563f, 0.0281f, -0.0002f, 0.0101f, -0.133f, 0.9911f, -0.1893f, 0.0561f, 0.082f],
        ["30:0"] = [-0.207f, -0.0116f, -0.0235f, 0.0129f, -0.0499f, 0.1516f, 0.9871f, 0.0255f, 0.0107f, 0.0048f],
        ["30:1"] = [0.207f, -0.0116f, -0.0235f, 0.0129f, 0.0499f, -0.1516f, 0.9871f, -0.0255f, 0.0107f, 0.0048f],
        ["32:0"] = [-0.0786f, -0.1069f, 0.1996f, 0.119f, -0.1314f, 0.2818f, 0.9429f, 0.0098f, -0.018f, 0.0027f],
        ["32:1"] = [0.0786f, -0.1069f, 0.1996f, 0.119f, 0.1314f, -0.2818f, 0.9429f, -0.0098f, -0.018f, 0.0027f],
        ["33:0"] = [0.0096f, -0.2683f, -0.0513f, 0.0015f, -0.1941f, 0.0269f, 0.9806f, -0.0467f, 0.1074f, 0.2522f],
        ["33:1"] = [-0.1614f, -0.2176f, -0.0434f, 0.0684f, 0.3025f, -0.0928f, 0.9461f, 0f, 0f, 0f],
        ["34:0"] = [0.009f, 0.0197f, -0.0582f, 0f, 0f, 0f, 1f, 0f, 0f, 0f],
        ["35:0"] = [-0.0025f, -0.1199f, 0.0055f, 0f, 0f, 0f, 1f, 0f, 0f, 0f],
        ["35:1"] = [0.0025f, -0.1199f, 0.0055f, 0f, 0f, 0f, 1f, 0f, 0f, 0f],
        ["39:0"] = [-0.0102f, -0.0947f, -0.0114f, 0f, 0f, 0f, 1f, 0f, 0f, 0f],
        ["39:1"] = [0.0102f, -0.0947f, -0.0114f, 0f, 0f, 0f, 1f, 0f, 0f, 0f],
        ["42:0"] = [-0.0066f, 0.0032f, -0.0377f, 0.1681f, -0.5422f, 0.4026f, 0.7181f, 0.9056f, 0.2429f, -0.0806f],
        ["42:1"] = [0.0066f, 0.0032f, -0.0377f, 0.1681f, 0.5422f, -0.4026f, 0.7181f, -0.9056f, 0.2429f, -0.0806f],
        ["phone:1:1"] = [-0.0947f, 0.0575f, 0.0518f, 0f, 0f, 0f, 1f, 0f, 0f, 0f],
        ["phone:2:1"] = [-0.0852f, 0.0029f, 0.0832f, 0.0164f, -0.2124f, -0.0651f, 0.9749f, 0.3491f, 0.5584f, 0.1261f],
        ["phone:3:1"] = [-0.0412f, -0.1907f, 0.1007f, 0f, 0f, 0f, 1f, 0f, 0f, 0f],
        ["phone:4:1"] = [-0.091f, -0.1819f, 0.201f, 0f, 0f, 0f, 1f, 0f, 0f, 0f],
        ["phone:9:1"] = [-0.1046f, -0.1025f, 0.0368f, 0f, 0f, 0f, 1f, 0f, 0f, 0f],
        ["phone:39:0"] = [0.1086f, -0.0106f, 0.0279f, 0f, 0f, 0f, 1f, 0f, 0f, 0f],
        ["phone:42:0"] = [-0.0126f, -0.1238f, 0.0384f, 0.445f, 0.1335f, 0.5907f, 0.6597f, 0f, 0f, 0f],
        ["phone:42:1"] = [0.0451f, -0.0283f, -0.0086f, 0f, 0f, 0f, 1f, -0.3309f, 0.1735f, 0.1209f],
    };
}
