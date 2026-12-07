using UnityEngine;

public class DosimeterVisualizer : MonoBehaviour
{
    public Renderer targetRenderer;
    public Gradient doseGradient;

    private DosimeterData doseData;
    private MaterialPropertyBlock _propertyBlock = new MaterialPropertyBlock();

    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int ColorId = Shader.PropertyToID("_Color");

    private void Awake()
    {
        if (targetRenderer == null) targetRenderer = GetComponent<Renderer>();
        EnsureGradient();
    }

    private void Start()
    {
        if (doseData == null)
        {
            RadiationInteractables interactable = GetComponentInParent<RadiationInteractables>();
            if (interactable != null) Initialize(interactable.DoseData);
        }
    }

    public void Initialize(DosimeterData data)
    {
        if (doseData != null) doseData.OnDoseChanged -= UpdateColor;

        doseData = data;

        if (doseData != null)
        {
            doseData.OnDoseChanged += UpdateColor;
            UpdateColor(doseData.CurrentDose / doseData.MaxDose);
        }
    }

    private void UpdateColor(float dosePercent)
    {
        if (targetRenderer == null) targetRenderer = GetComponent<Renderer>();
        if (targetRenderer == null) return;

        if (_propertyBlock == null) _propertyBlock = new MaterialPropertyBlock();

        EnsureGradient();

        Color newColor = doseGradient.Evaluate(Mathf.Clamp01(dosePercent));

        targetRenderer.GetPropertyBlock(_propertyBlock);
        _propertyBlock.SetColor(BaseColorId, newColor);
        _propertyBlock.SetColor(ColorId, newColor);
        targetRenderer.SetPropertyBlock(_propertyBlock);
    }

    private void EnsureGradient()
    {
        if (doseGradient == null || doseGradient.colorKeys.Length == 0)
        {
            doseGradient = new Gradient();
            doseGradient.SetKeys(
                new GradientColorKey[]
                {
                    new GradientColorKey(Color.green, 0f),
                    new GradientColorKey(Color.yellow, 0.5f),
                    new GradientColorKey(Color.red, 1f)
                },
                new GradientAlphaKey[]
                {
                    new GradientAlphaKey(1f, 0f),
                    new GradientAlphaKey(1f, 1f)
                }
            );
        }
    }

    private void OnDestroy()
    {
        if (doseData != null) doseData.OnDoseChanged -= UpdateColor;
    }
}