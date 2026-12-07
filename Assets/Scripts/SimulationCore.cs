using System;
using UnityEngine;

public enum EmitterMode
{
    Sphere,
    Cone,
    Beam
}

public struct RadiationParticle
{
    public bool IsActive;
    public Vector3 Position;
    public Vector3 Velocity;
    public float LifeTime;
    public float MaxLifeTime;
    public float Charge;
    public float Intensity;
}

public interface IRadiationInteractable
{
    void Interact(ref RadiationParticle particle, float deltaTime, SimulationCore core);
}

public class SimulationCore
{
    public RadiationParticle[] Particles { get; private set; }
    public int MaxParticles { get; private set; }
    public int ActiveCount { get; private set; }

    public Vector3 EmitterPosition;
    public Vector3 EmitterDirection = Vector3.forward;
    public EmitterMode Mode = EmitterMode.Cone;
    public float ConeAngle = 30f;
    public float EmissionRate = 200f;
    public float ParticleSpeed = 8f;
    public float ParticleLifeTime = 4f;
    public float ParticleCharge = 1f;
    public float InitialIntensity = 1f;

    private float _spawnAccumulator;
    private readonly System.Random _random = new System.Random();

    public event Action<int> OnActiveCountChanged;

    public SimulationCore(int maxParticles = 5000)
    {
        MaxParticles = maxParticles;
        Particles = new RadiationParticle[maxParticles];
    }

    public void Step(float deltaTime, IRadiationInteractable[] interactables)
    {
        SpawnParticles(deltaTime);

        int active = 0;
        for (int i = 0; i < MaxParticles; i++)
        {
            if (!Particles[i].IsActive) continue;

            Particles[i].LifeTime += deltaTime;
            if (Particles[i].LifeTime >= Particles[i].MaxLifeTime || Particles[i].Intensity <= 0.01f)
            {
                Particles[i].IsActive = false;
                continue;
            }

            if (interactables != null)
            {
                for (int j = 0; j < interactables.Length; j++)
                {
                    interactables[j].Interact(ref Particles[i], deltaTime, this);
                    if (!Particles[i].IsActive) break;
                }
            }

            if (!Particles[i].IsActive) continue;

            Particles[i].Position += Particles[i].Velocity * deltaTime;

            float distSq = (Particles[i].Position - EmitterPosition).sqrMagnitude;
            float attenuation = 1f / (1f + distSq * 0.05f);
            Particles[i].Intensity = Mathf.Min(Particles[i].Intensity, InitialIntensity * attenuation);

            active++;
        }

        if (ActiveCount != active)
        {
            ActiveCount = active;
            OnActiveCountChanged?.Invoke(ActiveCount);
        }
    }

    private void SpawnParticles(float deltaTime)
    {
        _spawnAccumulator += EmissionRate * deltaTime;
        int toSpawn = (int)_spawnAccumulator;
        _spawnAccumulator -= toSpawn;

        for (int s = 0; s < toSpawn; s++)
        {
            Vector3 dir = GetSpawnDirection();
            EmitSingleParticle(EmitterPosition, dir * ParticleSpeed, ParticleLifeTime, ParticleCharge, InitialIntensity);
        }
    }

    public void EmitSingleParticle(Vector3 pos, Vector3 vel, float lifeTime, float charge, float intensity)
    {
        for (int i = 0; i < MaxParticles; i++)
        {
            if (!Particles[i].IsActive)
            {
                Particles[i] = new RadiationParticle
                {
                    IsActive = true,
                    Position = pos,
                    Velocity = vel,
                    LifeTime = 0f,
                    MaxLifeTime = lifeTime,
                    Charge = charge,
                    Intensity = intensity
                };
                return;
            }
        }
    }

    private Vector3 GetSpawnDirection()
    {
        Vector3 forward = EmitterDirection.sqrMagnitude > 0.001f ? EmitterDirection.normalized : Vector3.forward;

        if (Mode == EmitterMode.Beam)
            return forward;

        if (Mode == EmitterMode.Sphere)
        {
            float z = (float)(_random.NextDouble() * 2.0 - 1.0);
            float theta = (float)(_random.NextDouble() * 2.0 * Math.PI);
            float r = Mathf.Sqrt(1f - z * z);
            return new Vector3(r * Mathf.Cos(theta), r * Mathf.Sin(theta), z);
        }

        float halfAngleRad = ConeAngle * 0.5f * Mathf.Deg2Rad;
        float cosAngle = Mathf.Lerp(Mathf.Cos(halfAngleRad), 1f, (float)_random.NextDouble());
        float phi = (float)(_random.NextDouble() * 2.0 * Math.PI);
        float sinAngle = Mathf.Sqrt(1f - cosAngle * cosAngle);

        Vector3 localDir = new Vector3(sinAngle * Mathf.Cos(phi), sinAngle * Mathf.Sin(phi), cosAngle);
        return Quaternion.FromToRotation(Vector3.forward, forward) * localDir;
    }

    public void Clear()
    {
        for (int i = 0; i < MaxParticles; i++)
            Particles[i].IsActive = false;
        ActiveCount = 0;
        OnActiveCountChanged?.Invoke(0);
    }
}
