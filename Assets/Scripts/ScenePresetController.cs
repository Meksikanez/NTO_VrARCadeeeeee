using UnityEngine;

public class ScenePresetController : MonoBehaviour
{
    public GameObject Scene1_Walls;
    public GameObject Scene2_MirrorMag;
    public GameObject Scene3_Reactor;
    public GameObject Dosimeters;

    private void Awake()
    {
        if (Scene1_Walls == null) Scene1_Walls = GameObject.Find("Scene1_Walls");
        if (Scene2_MirrorMag == null) Scene2_MirrorMag = GameObject.Find("Scene2_MirrorMag");
        if (Scene3_Reactor == null) Scene3_Reactor = GameObject.Find("Scene3_Reactor");
        if (Dosimeters == null) Dosimeters = GameObject.Find("Dosimeters");
    }

    private void Start()
    {
        ActivatePreset(1);
    }

    public void ActivatePreset(int index)
    {
        if (Scene1_Walls != null) Scene1_Walls.SetActive(index == 1);
        if (Scene2_MirrorMag != null) Scene2_MirrorMag.SetActive(index == 2);
        if (Scene3_Reactor != null) Scene3_Reactor.SetActive(index == 3);

        if (Dosimeters != null) Dosimeters.SetActive(true);

        if (SimulationManager.Instance != null)
        {
            SimulationManager.Instance.Core.Clear();

            if (index == 1) SimulationManager.Instance.Mode = EmitterMode.Cone;
            if (index == 2) SimulationManager.Instance.Mode = EmitterMode.Beam;
            if (index == 3) SimulationManager.Instance.Mode = EmitterMode.Sphere;

            Object[] allObjects = FindObjectsOfType(typeof(RadiationInteractables));
            for (int i = 0; allObjects.Length > i; i++)
            {
                RadiationInteractables item = allObjects[i] as RadiationInteractables;
                if (item != null) item.ResetDose();
            }
        }
    }
}
