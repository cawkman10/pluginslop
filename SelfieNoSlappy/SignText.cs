using System;
using System.Globalization;
using System.Numerics;
using System.Text;
using System.Text.Json;

namespace PhoneSelfie;

/// <summary>The signs in what pairs are told, out and in, and a hand's edit as the numbers it's kept and sent as.</summary>
internal static class SignText {

    internal static SignEditData? SignEditRead(float[]? e) {
        if(e == null || e.Length is not (7 or 10 or 11)) return null;
        return SignEditClamp(new(new Vector3(e[0], e[1], e[2]), new Quaternion(e[3], e[4], e[5], e[6]), e.Length >= 10 ? new Vector3(e[7], e[8], e[9]) : Vector3.Zero, e.Length == 11 ? e[10] : 0));
    }

    internal static SignEditData? SignEditClamp(SignEditData e) {
        var (move, turn, elbow) = (e.Move, e.Turn, e.Elbow);
        if(!float.IsFinite(move.LengthSquared()) || !float.IsFinite(turn.LengthSquared()) || turn.LengthSquared() < 1e-6f || !float.IsFinite(elbow.LengthSquared())) return null;
        if(move.Length() > 2f) move = Vector3.Normalize(move) * 2f;   // (anywhere the arm reaches - PoseSign keeps it in reach)
        if(elbow.Length() > 3f) elbow = Vector3.Normalize(elbow) * 3f;
        return new(move, Quaternion.Normalize(turn), elbow, SwingWrap(e.Swing));
    }
}
