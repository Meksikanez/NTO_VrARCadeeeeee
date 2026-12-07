
using System;
using UnityEngine;

public class DosimeterData
{
    public float CurrentDose { get; private set; }
    public float MaxDose { get; private set; }

    public event Action<float> OnDoseChanged;

    public DosimeterData(float maxDose)
    {
        MaxDose = Mathf.Max(0.001f, maxDose);
        CurrentDose = 0f;
    }

    public void AddRadiation(float amount)
    {
        if (amount <= 0f || CurrentDose >= MaxDose)
            return;

        CurrentDose = Mathf.Clamp(
            CurrentDose + amount,
            0f,
            MaxDose
        );

        NotifyChanged();
    }

    public void ConsumeRadiation(float amount)
    {
        if (amount <= 0f || CurrentDose <= 0f)
            return;

        CurrentDose = Mathf.Clamp(
            CurrentDose - amount,
            0f,
            MaxDose
        );

        NotifyChanged();
    }

    public void ResetDose()
    {
        CurrentDose = 0f;
        NotifyChanged();
    }

    private void NotifyChanged()
    {
        float normalizedDose = CurrentDose / MaxDose;
        OnDoseChanged?.Invoke(normalizedDose);
    }
}
