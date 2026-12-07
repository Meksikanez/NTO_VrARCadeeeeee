using UnityEngine;

public class SimulationRenderer : MonoBehaviour
{
    public Mesh ParticleMesh;
    public Material ParticleMaterial;
    public float BaseScale = 0.08f;

    private readonly Matrix4x4[] _matrices = new Matrix4x4[1023];
    private readonly Vector4[] _colors = new Vector4[1023];
    private MaterialPropertyBlock _propertyBlock;

    private void Awake()
    {
        _propertyBlock = new MaterialPropertyBlock();

        if (ParticleMesh == null)
        {
            GameObject temp = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            ParticleMesh = (temp.GetComponent(typeof(MeshFilter)) as MeshFilter).sharedMesh;
            Destroy(temp);
        }

        if (ParticleMaterial == null)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
            ParticleMaterial = new Material(shader);
        }
        ParticleMaterial.enableInstancing = true;
    }

    public void Render(SimulationCore core)
    {
        if (core == null || ParticleMesh == null || ParticleMaterial == null) return;

        var particles = core.Particles;
        int batchCount = 0;

        for (int i = 0; particles.Length > i; i++)
        {
            if (!particles[i].IsActive) continue;

            float scale = BaseScale * Mathf.Clamp(particles[i].Intensity, 0.5f, 3.0f);
            _matrices[batchCount] = Matrix4x4.TRS(particles[i].Position, Quaternion.identity, Vector3.one * scale);

            Color col = Color.yellow;
            if (particles[i].Charge > 0) col = Color.green;
            else if (0 > particles[i].Charge) col = Color.cyan;
            col.a = particles[i].Intensity;

            _colors[batchCount] = col;
            batchCount++;

            if (batchCount == 1023)
            {
                DrawBatch(batchCount);
                batchCount = 0;
            }
        }

        if (batchCount > 0)
        {
            DrawBatch(batchCount);
        }
    }

    private void DrawBatch(int count)
    {
        _propertyBlock.SetVectorArray("_BaseColor", _colors);
        Graphics.DrawMeshInstanced(ParticleMesh, 0, ParticleMaterial, _matrices, count, _propertyBlock);
    }
}
