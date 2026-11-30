using System.Numerics;

namespace Acoustics;

/// <summary>
/// An <see cref="IAcousticWorld"/> made of an <see cref="IAcousticField"/> by sphere tracing, for a
/// host that has a field of distances and no ray call.
/// </summary>
/// <remarks>
/// <para>
/// A ray steps by the distance the field gives, which is the longest step that cannot pass a
/// surface, and a hit is a point within <see cref="Tolerance"/> of one. The hit lies on the side
/// the ray came from, so the point of an entering hit is outside the solid and of a leaving hit
/// inside it, and a ray restarted from a hit must step past it by at least twice the tolerance,
/// which
/// <see cref="Propagation.Skin"/> does by default.
/// </para>
/// <para>
/// A ray that starts inside a solid has <see cref="AcousticHit.FromInside"/> true on the hit that
/// leaves it. The normal is the field's gradient by central differences, turned to face against the
/// ray.
/// </para>
/// </remarks>
public sealed class FieldCaster : IAcousticWorld
{
    private readonly IAcousticField _field;
    private readonly Func<Vector3, int> _surfaceAt;
    private float _tolerance = 0.001f;

    /// <summary>A caster over a field.</summary>
    /// <param name="field">The field to trace.</param>
    /// <param name="surfaceAt">Gives the surface id at a point on a surface.</param>
    public FieldCaster(IAcousticField field, Func<Vector3, int> surfaceAt)
    {
        _field = field ?? throw new ArgumentNullException(nameof(field));
        _surfaceAt = surfaceAt ?? throw new ArgumentNullException(nameof(surfaceAt));
    }

    /// <summary>The field this caster traces, which the bending round an edge reads for free
    /// cells.</summary>
    public IAcousticField Field => _field;

    /// <summary>How near a surface in meters a point is taken to lie on it, above zero.</summary>
    public float Tolerance
    {
        get => _tolerance;
        set => _tolerance = value > 0f && float.IsFinite(value)
            ? value
            : throw new ArgumentOutOfRangeException(nameof(value), value, "The tolerance must be above zero.");
    }

    /// <summary>The most steps a ray takes before it is taken to have missed.</summary>
    public int MaxSteps { get; set; } = 256;

    /// <inheritdoc />
    public bool Cast(Vector3 origin, Vector3 direction, float maxDistance, out AcousticHit hit)
    {
        hit = default;
        var inside = _field.Distance(origin) < 0f;
        var travelled = 0f;
        for (var step = 0; step < MaxSteps && travelled <= maxDistance; step++)
        {
            var point = origin + direction * travelled;
            var distance = _field.Distance(point);

            // From outside a surface is reached as the distance falls to the tolerance, and from
            // inside as the negative distance rises to it.
            var reached = inside ? distance >= -_tolerance : distance <= _tolerance;
            if (reached)
            {
                var normal = Gradient(point);
                hit = new AcousticHit(travelled, point, inside ? -normal : normal, _surfaceAt(point), inside);
                return true;
            }

            travelled += MathF.Max(MathF.Abs(distance), _tolerance);
        }

        return false;
    }

    private Vector3 Gradient(Vector3 point)
    {
        var e = _tolerance;
        var gradient = new Vector3(
            _field.Distance(point + new Vector3(e, 0, 0)) - _field.Distance(point - new Vector3(e, 0, 0)),
            _field.Distance(point + new Vector3(0, e, 0)) - _field.Distance(point - new Vector3(0, e, 0)),
            _field.Distance(point + new Vector3(0, 0, e)) - _field.Distance(point - new Vector3(0, 0, e)));
        return gradient.LengthSquared() > 0f ? Vector3.Normalize(gradient) : Vector3.UnitY;
    }
}
