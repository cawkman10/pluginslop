namespace GrabbySlappy;

/// <summary>Whose bodies are measured before the others': nobody's in a hurry here.</summary>
internal sealed class MeasuredTurns {
    internal MeasuredTie Tied(nint actor) => MeasuredTie.None;
    internal nint[] ShotAt() => [];
}
