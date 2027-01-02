using CustomizePlus.Core.Extensions;
using Newtonsoft.Json;
using System.Runtime.Serialization;

namespace CustomizePlus.Core.Data;

//not the correct terms but they double as user-visible labels so ¯\_(ツ)_/¯
public enum BoneAttribute
{
    //hard-coding the backing values for legacy purposes
    Position = 0,
    Rotation = 1,
    Scale = 2,
    ChildScaling = 3
}

[Serializable]
public class BoneTransform
{
    //TODO if if ever becomes a point of concern, I might be able to marginally speed things up
    //by natively storing translation and scaling values as their own vector4s
    //that way the cost of translating back and forth to vector3s would be frontloaded
    //to when the user is updating things instead of during the render loop

    /// <summary> Increased whenever any transform anywhere is changed. </summary>
    internal static int GlobalRevision => System.Threading.Volatile.Read(ref _globalRevision);
    private static int _globalRevision;

    /// <summary> Increased whenever this transform is changed. Values derived from the transform are only calculated again if this moved. </summary>
    internal int Revision { get; private set; }

    private void Changed()
    {
        ++Revision;
        System.Threading.Interlocked.Increment(ref _globalRevision);
    }

    private void Set<T>(ref T field, T value) where T : IEquatable<T>
    {
        if (field.Equals(value))
            return;

        field = value;
        Changed();
    }

    public BoneTransform()
    {
        Translation = Vector3.Zero;
        Rotation = Vector3.Zero;
        Scaling = Vector3.One;
        ChildScaling = Vector3.One;
    }

    public BoneTransform(BoneTransform original)
    {
        UpdateToMatch(original);
    }

    private Vector3 _translation;
    public Vector3 Translation
    {
        get => _translation;
        set => Set(ref _translation, ClampVector(value));
    }

    private Vector3 _rotation;
    public Vector3 Rotation
    {
        get => _rotation;
        set => Set(ref _rotation, ClampAngles(value));
    }

    private Vector3 _scaling;
    public Vector3 Scaling
    {
        get => _scaling;
        set => Set(ref _scaling, ClampVector(value));
    }

    private Vector3 _childScaling;
    public Vector3 ChildScaling
    {
        get => _childScaling;
        set => Set(ref _childScaling, ClampVector(value));
    }

    private bool _propagateTranslation;
    [JsonProperty(Order = -2)] //keeps the order in saved files the same as in Customize+
    public bool PropagateTranslation
    {
        get => _propagateTranslation;
        set => Set(ref _propagateTranslation, value);
    }

    private bool _propagateRotation;
    [JsonProperty(Order = -2)]
    public bool PropagateRotation
    {
        get => _propagateRotation;
        set => Set(ref _propagateRotation, value);
    }

    private bool _propagateScale;
    [JsonProperty(Order = -2)]
    public bool PropagateScale
    {
        get => _propagateScale;
        set => Set(ref _propagateScale, value);
    }

    private bool _childScalingIndependent;
    [JsonProperty(Order = -2)]
    public bool ChildScalingIndependent
    {
        get => _childScalingIndependent;
        set => Set(ref _childScalingIndependent, value);
    }

    public bool ShouldSerializeChildScaling() => ChildScalingIndependent;

    [OnDeserialized]
    internal void OnDeserialized(StreamingContext context)
    {
        //Sanitize all values on deserialization
        _translation = ClampToDefaultLimits(_translation);
        _rotation = ClampAngles(_rotation);
        _scaling = ClampToDefaultLimits(_scaling);

        if (_childScaling == Vector3.Zero && !ChildScalingIndependent)
            _childScaling = Vector3.One;
        else
            _childScaling = ClampToDefaultLimits(_childScaling);

        Changed();
    }

    //"considerPropagationAsEdit" only should be true if you know what you are doing
    //currently is here only to allow bones to be not removed when live editing is off in the editor and propagation is on on the bone
    public bool IsEdited(bool considerPropagationAsEdit = false)
    {
        bool propagation = false;
        if (considerPropagationAsEdit)
            propagation = PropagateTranslation || PropagateRotation || PropagateScale;

        return !Translation.IsApproximately(Vector3.Zero, 0.00001f)
               || !Rotation.IsApproximately(Vector3.Zero, 0.1f)
               || !Scaling.IsApproximately(Vector3.One, 0.00001f)
               || (ChildScalingIndependent && !ChildScaling.IsApproximately(Vector3.One, 0.00001f))
               || propagation;
    }

    public BoneTransform DeepCopy()
    {
        return new BoneTransform
        {
            Translation = Translation,
            Rotation = Rotation,
            Scaling = Scaling,
            PropagateTranslation = PropagateTranslation,
            PropagateRotation = PropagateRotation,
            PropagateScale = PropagateScale,
            ChildScaling = ChildScaling,
            ChildScalingIndependent = ChildScalingIndependent
        };
    }

    public void UpdateAttribute(BoneAttribute which, Vector3 newValue, bool shouldPropagate)
    {
        if (which == BoneAttribute.Position)
        {
            Translation = newValue;
            PropagateTranslation = shouldPropagate;
        }
        else if (which == BoneAttribute.Rotation)
        {
            Rotation = newValue;
            PropagateRotation = shouldPropagate;
        }
        else if (which == BoneAttribute.ChildScaling)
        {
            ChildScaling = newValue;
        }
        else
        {
            Scaling = newValue;
            PropagateScale = shouldPropagate;
            if (!shouldPropagate)
            {
                ChildScaling = Vector3.One;
                ChildScalingIndependent = false;
            }
        }
    }

    public void UpdateToMatch(BoneTransform newValues)
    {
        Translation = newValues.Translation;
        Rotation = newValues.Rotation;
        Scaling = newValues.Scaling;
        ChildScaling = newValues.ChildScaling;
        PropagateTranslation = newValues.PropagateTranslation;
        PropagateRotation = newValues.PropagateRotation;
        PropagateScale = newValues.PropagateScale;
        ChildScalingIndependent = newValues.ChildScalingIndependent;
    }

    /// <summary>
    ///     Flip a bone's transforms from left to right, so you can use it to update its sibling.
    ///     IVCS bones need to use the special reflection instead.
    /// </summary>
    public BoneTransform GetStandardReflection()
    {
        return new BoneTransform
        {
            Translation = new Vector3(Translation.X, Translation.Y, -1 * Translation.Z),
            Rotation = new Vector3(-1 * Rotation.X, -1 * Rotation.Y, Rotation.Z),
            Scaling = Scaling,
            ChildScaling = ChildScaling,
            PropagateTranslation = PropagateTranslation,
            PropagateRotation = PropagateRotation,
            PropagateScale = PropagateScale,
            ChildScalingIndependent = ChildScalingIndependent
        };
    }

    /// <summary>
    ///     Flip a bone's transforms from left to right, so you can use it to update its sibling.
    ///     IVCS bones are oriented in a system with different symmetries, so they're handled specially.
    /// </summary>
    public BoneTransform GetSpecialReflection()
    {
        return new BoneTransform
        {
            Translation = new Vector3(Translation.X, -1 * Translation.Y, Translation.Z),
            Rotation = new Vector3(Rotation.X, -1 * Rotation.Y, -1 * Rotation.Z),
            Scaling = Scaling,
            ChildScaling = ChildScaling,
            PropagateTranslation = PropagateTranslation,
            PropagateRotation = PropagateRotation,
            PropagateScale = PropagateScale,
            ChildScalingIndependent = ChildScalingIndependent
        };
    }

    /// <summary>
    /// Sanitize all vectors inside of this container.
    /// </summary>
    private void Sanitize()
    {
        _translation = ClampVector(_translation);
        _rotation = ClampAngles(_rotation);
        _scaling = ClampVector(_scaling);
        _childScaling = _childScaling == Vector3.Zero ? Vector3.One : ClampVector(_childScaling);
    }

    /// <summary>
    /// Clamp all vector values to be within allowed limits.
    /// </summary>
    private Vector3 ClampVector(Vector3 vector)
    {
        return new Vector3
        {
            X = Math.Clamp(vector.X, Constants.MinVectorValueLimit, Constants.MaxVectorValueLimit),
            Y = Math.Clamp(vector.Y, Constants.MinVectorValueLimit, Constants.MaxVectorValueLimit),
            Z = Math.Clamp(vector.Z, Constants.MinVectorValueLimit, Constants.MaxVectorValueLimit)
        };
    }

    private static Vector3 ClampAngles(Vector3 rotVec)
    {
        static float Clamp(float angle)
        {
            if (angle > 180)
                angle -= 360;
            else if (angle < -180)
                angle += 360;

            return angle;
        }

        rotVec.X = Clamp(rotVec.X);
        rotVec.Y = Clamp(rotVec.Y);
        rotVec.Z = Clamp(rotVec.Z);

        return rotVec;
    }

    /// <summary>
    ///     Clamp all vector values to be within allowed limits.
    /// </summary>
    private static Vector3 ClampToDefaultLimits(Vector3 vector)
    {
        vector.X = Math.Clamp(vector.X, Constants.MinVectorValueLimit, Constants.MaxVectorValueLimit);
        vector.Y = Math.Clamp(vector.Y, Constants.MinVectorValueLimit, Constants.MaxVectorValueLimit);
        vector.Z = Math.Clamp(vector.Z, Constants.MinVectorValueLimit, Constants.MaxVectorValueLimit);

        return vector;
    }
}