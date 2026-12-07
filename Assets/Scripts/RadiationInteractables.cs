using UnityEngine;

public enum InteractableType
{
    SolidShield,
    AbsorberWall,
    Mirror,
    ModeratorZone,
    Magnet,
    DosimeterTarget,
    GasCloud,
    Reflector
}

[RequireComponent(typeof(Collider))]
public class RadiationInteractables : MonoBehaviour, IRadiationInteractable
{
    public InteractableType Type = InteractableType.AbsorberWall;

    [Range(0.1f, 10f)] public float WallThickness = 1.0f;
    [Range(0.1f, 5f)] public float MaterialDensity = 1.5f;

    [Range(0.05f, 0.99f)] public float SlowdownFactor = 0.25f;
    [Range(0.5f, 1f)] public float Reflectivity = 0.95f;

    public bool IsMagnetActive = true;
    public float MagneticStrength = 15f;
    public float MagneticRadius = 5f;

    public float MaxSafeDose = 40f;
    public bool EnableSecondaryEmission = false;
    [Range(0.05f, 1f)] public float EmissionThresholdPercent = 0.15f;
    public int SecondaryBurstCount = 3;
    public float RadiationDecayPerSecond = 1.0f;

    public DosimeterData DoseData { get; private set; }
    private DosimeterVisualizer _visualizer;
    private Collider _collider;
    private float _emitTimer;

    private bool IsEmitterRod()
    {
        string lowerName = gameObject.name.ToLower();
        return lowerName.Contains("isluch") || lowerName.Contains("izluch") || lowerName.Contains("rod");
    }

    private void Awake()
    {
        _collider = GetComponent<Collider>();
        DoseData = new DosimeterData(MaxSafeDose);

        if (IsEmitterRod())
        {
            Type = InteractableType.DosimeterTarget;
            EnableSecondaryEmission = true;
        }

        if (Type == InteractableType.DosimeterTarget)
        {
            _visualizer = GetComponent<DosimeterVisualizer>();
            if (_visualizer == null) _visualizer = gameObject.AddComponent<DosimeterVisualizer>();
            _visualizer.Initialize(DoseData);
        }
    }

    private void Start()
    {
        if (SimulationManager.Instance != null) SimulationManager.Instance.RegisterInteractable(this);
    }

    private void OnEnable()
    {
        if (IsEmitterRod())
        {
            Type = InteractableType.DosimeterTarget;
            EnableSecondaryEmission = true;
        }
        if (SimulationManager.Instance != null) SimulationManager.Instance.RegisterInteractable(this);
    }

    private void OnDisable()
    {
        if (SimulationManager.Instance != null) SimulationManager.Instance.UnregisterInteractable(this);
    }

    private void Update()
    {
        if (Input.GetKeyDown(KeyCode.T) && DoseData != null)
        {
            DoseData.AddRadiation(25f);
        }

        if (Type != InteractableType.DosimeterTarget || !EnableSecondaryEmission) return;
        if (SimulationManager.Instance == null || DoseData == null) return;

        float doseRatio = DoseData.CurrentDose / DoseData.MaxDose;
        if (doseRatio >= EmissionThresholdPercent)
        {
            DoseData.ConsumeRadiation(RadiationDecayPerSecond * Time.deltaTime);

            _emitTimer += Time.deltaTime;
            float interval = Mathf.Lerp(0.18f, 0.04f, doseRatio);

            if (_emitTimer >= interval)
            {
                _emitTimer = 0f;
                float radius = _collider != null ? _collider.bounds.extents.magnitude + 0.4f : 1.2f;

                for (int i = 0; i < SecondaryBurstCount; i++)
                {
                    Vector3 randomDir = Random.onUnitSphere;
                    Vector3 spawnPos = _collider.bounds.center + randomDir * radius;
                    SimulationManager.Instance.Core.EmitSingleParticle(
                        spawnPos,
                        randomDir * 6.0f,
                        4.0f,
                        0f,
                        2.5f
                    );
                }
            }
        }
    }

    public void Interact(ref RadiationParticle particle, float deltaTime, SimulationCore core)
    {
        if (_collider == null) return;

        if (Type == InteractableType.Magnet)
        {
            if (!IsMagnetActive) return;

            Vector3 toMagnet = transform.position - particle.Position;
            float dist = toMagnet.magnitude;

            if (dist < MagneticRadius && dist > 0.1f && Mathf.Abs(particle.Charge) > 0.01f)
            {
                Vector3 bField = transform.up * (MagneticStrength / (dist * dist));
                Vector3 lorentzForce = particle.Charge * Vector3.Cross(particle.Velocity, bField);
                particle.Velocity += lorentzForce * deltaTime;
            }
            return;
        }

        if (Type == InteractableType.Reflector)
        {
            BoxCollider box = _collider as BoxCollider;
            if (box == null) return;

            Vector3 localPos = transform.InverseTransformPoint(particle.Position);
            Vector3 localVel = transform.InverseTransformDirection(particle.Velocity);

            Vector3 half = box.size * 0.5f;
            Vector3 min = box.center - half;
            Vector3 max = box.center + half;

            bool inside =
                localPos.x >= min.x && localPos.x <= max.x &&
                localPos.y >= min.y && localPos.y <= max.y &&
                localPos.z >= min.z && localPos.z <= max.z;

            if (!inside) return;

            Vector3 next = localPos + localVel * deltaTime;
            bool bounced = false;

            if (next.x < min.x) { localVel.x = Mathf.Abs(localVel.x); next.x = min.x + 0.01f; bounced = true; }
            else if (next.x > max.x) { localVel.x = -Mathf.Abs(localVel.x); next.x = max.x - 0.01f; bounced = true; }

            if (next.y < min.y) { localVel.y = Mathf.Abs(localVel.y); next.y = min.y + 0.01f; bounced = true; }
            else if (next.y > max.y) { localVel.y = -Mathf.Abs(localVel.y); next.y = max.y - 0.01f; bounced = true; }

            if (next.z < min.z) { localVel.z = Mathf.Abs(localVel.z); next.z = min.z + 0.01f; bounced = true; }
            else if (next.z > max.z) { localVel.z = -Mathf.Abs(localVel.z); next.z = max.z - 0.01f; bounced = true; }

            if (bounced)
            {
                particle.Velocity = transform.TransformDirection(localVel) * Reflectivity;
                particle.Position = transform.TransformPoint(next);
            }
            return;
        }

        Vector3 step = particle.Velocity * deltaTime;
        float stepDist = step.magnitude;
        Vector3 nextPos = particle.Position + step;

        bool isInside = _collider.bounds.Contains(particle.Position) || _collider.bounds.Contains(nextPos);
        if (!isInside && stepDist > 0.0001f)
        {
            Ray stepRay = new Ray(particle.Position, step / stepDist);
            if (_collider.bounds.IntersectRay(stepRay, out float hitDist) && stepDist >= hitDist)
                isInside = true;
        }

        if (!isInside) return;

        if (Type == InteractableType.SolidShield)
        {
            particle.IsActive = false;
        }
        else if (Type == InteractableType.AbsorberWall)
        {
            if (MaterialDensity >= 4.8f)
            {
                particle.IsActive = false;
                return;
            }
            float effectiveTravel = Mathf.Max(stepDist, 0.15f);
            float attenuation = Mathf.Exp(-MaterialDensity * WallThickness * effectiveTravel * 1.6f);
            particle.Intensity *= attenuation;
            if (particle.Intensity < 0.05f) particle.IsActive = false;
        }
        else if (Type == InteractableType.Mirror)
        {
            Vector3 closest = _collider.ClosestPoint(particle.Position);
            Vector3 normal = (particle.Position - closest).normalized;
            if (normal.sqrMagnitude < 0.001f) normal = transform.forward;
            particle.Velocity = Vector3.Reflect(particle.Velocity, normal);
            particle.Position += normal * 0.15f;
            particle.Intensity *= 0.92f;
        }
        else if (Type == InteractableType.ModeratorZone)
        {
            particle.Velocity *= Mathf.Pow(SlowdownFactor, deltaTime * 3.0f);
            particle.Velocity += Random.insideUnitSphere * (1.2f * deltaTime);
        }
        else if (Type == InteractableType.DosimeterTarget)
        {
            Vector3 fromCenter = particle.Position - _collider.bounds.center;
            if (Vector3.Dot(particle.Velocity, fromCenter) > 0f) return;
            DoseData.AddRadiation(particle.Intensity * 6.0f);
            particle.IsActive = false;
        }
        else if (Type == InteractableType.GasCloud)
        {
            particle.Velocity *= Mathf.Pow(SlowdownFactor, deltaTime * 5.0f);
            particle.Velocity += Random.insideUnitSphere * (0.8f * deltaTime);
            if (particle.Velocity.magnitude < 0.3f)
                particle.Velocity = particle.Velocity.normalized * 0.3f;
        }
    }

    public void ResetDose()
    {
        _emitTimer = 0f;
        if (DoseData != null) DoseData.ResetDose();
    }
}