#nullable disable
// (from RP_Props/runtime/EffectCues.cs)
using System;
using System.Numerics;

namespace SlappyProps;

// The host owns AVFX playback. This file handles coordinates, scale and drink state.
public readonly record struct Cue(string Path, Vector3 Position, Quaternion Turn, float Scale);

/// <summary>Computes drink capacities, world socket positions, and AVFX cues for pouring, smoking, and vaping props.</summary>
public static class EffectCues
{
    public static float CapacityMl(PropRig rig)
    {
        if (rig.Kind=="shaker") return 500;
        if (rig.Kind!="drink") throw new ArgumentException("Expected a drink");
        float sum=0;
        for(int i=1;i<rig.Bands.Length;i++)
        {
            var a=rig.Bands[i-1]; var b=rig.Bands[i];
            sum+=(b[0]-a[0])*(a[1]*a[1]+a[1]*b[1]+b[1]*b[1]);
        }
        return sum*(MathF.PI/3)*1_000_000;
    }
    public static Vector3 Socket(PropRig rig, Vector3 grip, Quaternion turn, float size, Vector3 socket)
        => grip+Vector3.Transform((socket-rig.Anchor)*size,turn);
}
