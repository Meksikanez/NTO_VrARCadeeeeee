using System.Collections.Generic;
using UnityEngine;

public class SimulationManager : MonoBehaviour
{
    public static SimulationManager Instance { get; private set; }

    [Header("Ссылки")]
    public Transform EmitterTransform;
    public SimulationRenderer Renderer;

    [Header("Параметры излучателя")]
    public int MaxParticles = 5000;
    public EmitterMode Mode = EmitterMode.Cone;
    [Range(5f, 170f)] public float ConeAngle = 35f;
    public float EmissionRate = 300f;
    public float ParticleSpeed = 8f;
    public float ParticleLifeTime = 4f;
    public float ParticleCharge = 1f;

    public SimulationCore Core { get; private set; }
    private readonly List<IRadiationInteractable> _interactables = new List<IRadiationInteractable>();

    private void Awake()
    {
        Instance = this;
        Core = new SimulationCore(MaxParticles);
        if (Renderer == null) Renderer = GetComponent<SimulationRenderer>();
    }

    public void RegisterInteractable(IRadiationInteractable item)
    {
        if (!_interactables.Contains(item)) _interactables.Add(item);
    }

    public void UnregisterInteractable(IRadiationInteractable item)
    {
        _interactables.Remove(item);
    }

    private void Update()
    {
        if (EmitterTransform != null)
        {
            Core.EmitterPosition = EmitterTransform.position;
            Core.EmitterDirection = EmitterTransform.forward;
        }

        Core.Mode = Mode;
        Core.ConeAngle = ConeAngle;
        Core.EmissionRate = EmissionRate;
        Core.ParticleSpeed = ParticleSpeed;
        Core.ParticleLifeTime = ParticleLifeTime;
        Core.ParticleCharge = ParticleCharge;

        Core.Step(Time.deltaTime, _interactables.ToArray());
        if (Renderer != null) Renderer.Render(Core);
    }
}
