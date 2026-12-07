using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Profiling;

public class SimulationDebugUI : MonoBehaviour
{
    public GameObject DosimeterPrefab;
    public ScenePresetController PresetController;

    private readonly List<RadiationInteractables> _gasClouds = new List<RadiationInteractables>();
    private readonly Dictionary<RadiationInteractables, LineRenderer[]> _gasOutlines = new Dictionary<RadiationInteractables, LineRenderer[]>();
    private RadiationInteractables _hoveredGasCloud;

    private bool _showUI = true;
    private bool _isPaused = false;
    private float _simTimeScale = 1f;
    private float _deltaTime;
    private RadiationInteractables _selectedObject;
    private Camera _cam;
    private bool _isDragging;
    private Vector3 _dragOffset;
    private int _activeSceneIndex = 1;
    private int _gridCount = 2;
    private float _gridSpacing = 1.8f;
    private float _dosimeterSize = 0.8f;

    private readonly ArrayList _spawnedDosimeters = new ArrayList();
    private readonly Hashtable _initialScales = new Hashtable();

    private bool _stylesInitialized;
    private GUIStyle _panelStyle, _headerStyle, _labelStyle, _buttonStyle, _activeButtonStyle, _toggleStyle;
    private Texture2D _panelBgTex, _btnNormalTex, _btnHoverTex, _btnActiveTex;

    private const float ArenaLimit = 13.5f;
    private const float MinHeight = 0.35f;
    private const float MaxHeight = 7.5f;

    private LineRenderer[] _edgeRenderers;
    private const int EdgeCount = 12;

    private void Start()
    {
        _cam = Camera.main;
        if (PresetController == null)
            PresetController = FindObjectOfType<ScenePresetController>();
        RefreshGasClouds();
        CreateSelectionOutline();
    }

    private void OnDisable()
    {
        Time.timeScale = 1f;
        CameraController.IsDraggingObject = false;
    }

    private void Update()
    {
        if (Input.GetKeyDown(KeyCode.H)) _showUI = !_showUI;
        _deltaTime += (Time.unscaledDeltaTime - _deltaTime) * 0.1f;
        Time.timeScale = _isPaused ? 0f : _simTimeScale;
        UpdateGasCloudOutlines();
        HandleMouseSelectionAndDrag();
        HandleObjectRotation();
        UpdateSelectionOutline();
    }

    public void RefreshGasClouds()
    {
        _gasClouds.RemoveAll(c => c == null);

        var all = FindObjectsOfType<RadiationInteractables>(true);
        foreach (var item in all)
        {
            if (item == null || item.Type != InteractableType.GasCloud) continue;
            if (!_gasClouds.Contains(item)) _gasClouds.Add(item);
            if (_gasOutlines.ContainsKey(item)) continue;

            var edges = new LineRenderer[12];

            Shader shader = Shader.Find("Sprites/Default");
            if (shader == null) shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null) shader = Shader.Find("Unlit/Color");
            if (shader == null) return;

            for (int i = 0; i < 12; i++)
            {
                var go = new GameObject("GasEdge_" + item.GetEntityId() + "_" + i);
                go.transform.SetParent(transform);
                var lr = go.AddComponent<LineRenderer>();
                lr.material = new Material(shader);
                lr.startWidth = lr.endWidth = 0.05f;
                lr.positionCount = 2;
                lr.useWorldSpace = true;
                lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                lr.receiveShadows = false;
                lr.enabled = false;
                edges[i] = lr;
            }
            _gasOutlines[item] = edges;
        }
    }

    private void CreateSelectionOutline()
    {
        _edgeRenderers = new LineRenderer[EdgeCount];

        Shader lineShader = Shader.Find("Sprites/Default");
        if (lineShader == null) lineShader = Shader.Find("Unlit/Color");

        for (int i = 0; i < EdgeCount; i++)
        {
            GameObject edgeObj = new GameObject("SelectionEdge_" + i);
            edgeObj.transform.SetParent(transform);

            LineRenderer lr = edgeObj.AddComponent<LineRenderer>();
            lr.material = new Material(lineShader);
            lr.startColor = Color.red;
            lr.endColor = Color.red;
            lr.startWidth = 0.045f;
            lr.endWidth = 0.045f;
            lr.positionCount = 2;
            lr.useWorldSpace = true;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.receiveShadows = false;
            lr.enabled = false;

            _edgeRenderers[i] = lr;
        }
    }

    private void UpdateSelectionOutline()
    {
        bool hasSelection = _selectedObject != null && _selectedObject.gameObject.activeInHierarchy;
        Collider col = hasSelection ? _selectedObject.GetComponent<Collider>() : null;

        if (!hasSelection || col == null)
        {
            SetOutlineActive(false);
            return;
        }
        SetOutlineActive(true);
        DrawWireCube(col.bounds);
    }

    private void SetOutlineActive(bool active)
    {
        for (int i = 0; i < EdgeCount; i++)
            if (_edgeRenderers[i] != null)
                _edgeRenderers[i].enabled = active;
    }

    private void DrawWireCube(Bounds bounds)
    {
        Vector3 c = bounds.center;
        Vector3 e = bounds.extents;

        Vector3[] corners = new Vector3[8]
        {
            c + new Vector3(-e.x, -e.y, -e.z),
            c + new Vector3( e.x, -e.y, -e.z),
            c + new Vector3( e.x, -e.y,  e.z),
            c + new Vector3(-e.x, -e.y,  e.z),
            c + new Vector3(-e.x,  e.y, -e.z),
            c + new Vector3( e.x,  e.y, -e.z),
            c + new Vector3( e.x,  e.y,  e.z),
            c + new Vector3(-e.x,  e.y,  e.z)
        };

        int[][] edges = new int[][]
        {
            new[] {0,1}, new[] {1,2}, new[] {2,3}, new[] {3,0},
            new[] {4,5}, new[] {5,6}, new[] {6,7}, new[] {7,4},
            new[] {0,4}, new[] {1,5}, new[] {2,6}, new[] {3,7}
        };

        for (int i = 0; i < EdgeCount; i++)
        {
            _edgeRenderers[i].SetPosition(0, corners[edges[i][0]]);
            _edgeRenderers[i].SetPosition(1, corners[edges[i][1]]);
        }
    }

    private void UpdateGasCloudOutlines()
    {
        _hoveredGasCloud = null;

        if (_cam == null) _cam = Camera.main;
        if (_cam != null && Input.mousePresent)
        {
            Ray ray = _cam.ScreenPointToRay(Input.mousePosition);
            if (Physics.Raycast(ray, out RaycastHit hit))
            {
                var inter = hit.collider.GetComponent<RadiationInteractables>();
                if (inter != null && inter.Type == InteractableType.GasCloud)
                    _hoveredGasCloud = inter;
            }
        }

        foreach (var cloud in _gasClouds)
        {
            if (cloud == null || !_gasOutlines.ContainsKey(cloud)) continue;

            var edges = _gasOutlines[cloud];

            if (!cloud.gameObject.activeInHierarchy)
            {
                for (int i = 0; i < edges.Length; i++)
                    if (edges[i] != null) edges[i].enabled = false;
                continue;
            }

            bool isHovered = cloud == _hoveredGasCloud;
            Color color = isHovered ? Color.red : new Color(0.2f, 0.6f, 1f, 1f);

            var col = cloud.GetComponent<Collider>();
            if (col == null) continue;

            DrawWireCubeForEdges(col.bounds, edges, color);
        }
    }

    private void DrawWireCubeForEdges(Bounds bounds, LineRenderer[] edges, Color color)
    {
        Vector3 c = bounds.center;
        Vector3 e = bounds.extents;

        Vector3[] corners =
        {
            c + new Vector3(-e.x, -e.y, -e.z),
            c + new Vector3( e.x, -e.y, -e.z),
            c + new Vector3( e.x, -e.y,  e.z),
            c + new Vector3(-e.x, -e.y,  e.z),
            c + new Vector3(-e.x,  e.y, -e.z),
            c + new Vector3( e.x,  e.y, -e.z),
            c + new Vector3( e.x,  e.y,  e.z),
            c + new Vector3(-e.x,  e.y,  e.z)
        };

        int[][] edgeIndices =
        {
            new[]{0,1}, new[]{1,2}, new[]{2,3}, new[]{3,0},
            new[]{4,5}, new[]{5,6}, new[]{6,7}, new[]{7,4},
            new[]{0,4}, new[]{1,5}, new[]{2,6}, new[]{3,7}
        };

        for (int i = 0; i < 12; i++)
        {
            edges[i].startColor = edges[i].endColor = color;
            edges[i].SetPosition(0, corners[edgeIndices[i][0]]);
            edges[i].SetPosition(1, corners[edgeIndices[i][1]]);
            edges[i].enabled = true;
        }
    }

    private Vector3 ClampAndResolvePosition(Transform target, Vector3 desiredPos)
    {
        desiredPos.x = Mathf.Clamp(desiredPos.x, -ArenaLimit, ArenaLimit);
        desiredPos.z = Mathf.Clamp(desiredPos.z, -ArenaLimit, ArenaLimit);
        desiredPos.y = Mathf.Clamp(desiredPos.y, MinHeight, MaxHeight);
        Collider col = target.GetComponent<Collider>();
        if (col == null) return desiredPos;

        Vector3 halfExtents = col.bounds.extents * 0.92f;
        Collider[] hits = Physics.OverlapBox(desiredPos, halfExtents, target.rotation);
        for (int i = 0; i < hits.Length; i++)
        {
            if (hits[i] != col && !hits[i].isTrigger && hits[i].gameObject.name != "Cube")
                return target.position;
        }
        return desiredPos;
    }

    private void HandleObjectRotation()
    {
        if (_selectedObject == null) return;

        float rot = (Input.GetKey(KeyCode.E) ? 90f : 0f) - (Input.GetKey(KeyCode.Q) ? 90f : 0f);
        if (Mathf.Abs(rot) > 0.01f)
            _selectedObject.transform.Rotate(0f, rot * Time.unscaledDeltaTime, 0f, Space.World);

        float lift = (Input.GetKey(KeyCode.R) ? 4f : 0f) - (Input.GetKey(KeyCode.F) ? 4f : 0f);
        if (Mathf.Abs(lift) > 0.01f)
        {
            Vector3 pos = _selectedObject.transform.position;
            pos.y = Mathf.Clamp(pos.y + lift * Time.unscaledDeltaTime, MinHeight, MaxHeight);
            _selectedObject.transform.position = pos;
        }
    }

    private void HandleMouseSelectionAndDrag()
    {
        if (_cam == null) _cam = Camera.main;
        if (_cam == null) return;

        if (Input.GetMouseButtonDown(0) && GUIUtility.hotControl == 0)
        {
            Ray ray = _cam.ScreenPointToRay(Input.mousePosition);
            if (Physics.Raycast(ray, out RaycastHit hit))
            {
                var interactable = hit.collider.GetComponent<RadiationInteractables>();
                if (interactable != null)
                {
                    _selectedObject = interactable;
                    if (!_initialScales.ContainsKey(_selectedObject))
                        _initialScales[_selectedObject] = _selectedObject.transform.localScale;

                    Plane groundPlane = new Plane(Vector3.up, _selectedObject.transform.position);
                    if (groundPlane.Raycast(ray, out float enter))
                        _dragOffset = _selectedObject.transform.position - ray.GetPoint(enter);

                    _isDragging = true;
                    CameraController.IsDraggingObject = true;
                }
            }
        }

        if (_isDragging && Input.GetMouseButton(0) && _selectedObject != null)
        {
            Vector3 currentPos = _selectedObject.transform.position;
            bool isVerticalKey = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.R) || Input.GetKey(KeyCode.F);

            if (Input.GetKeyUp(KeyCode.LeftShift) || Input.GetKeyUp(KeyCode.R) || Input.GetKeyUp(KeyCode.F))
            {
                Plane groundPlane = new Plane(Vector3.up, currentPos);
                Ray ray = _cam.ScreenPointToRay(Input.mousePosition);
                if (groundPlane.Raycast(ray, out float enter))
                    _dragOffset = currentPos - ray.GetPoint(enter);
            }

            if (isVerticalKey)
            {
                if (Input.GetKey(KeyCode.LeftShift))
                {
                    float deltaY = Input.GetAxis("Mouse Y") * 0.35f;
                    currentPos.y = Mathf.Clamp(currentPos.y + deltaY, MinHeight, MaxHeight);
                    _selectedObject.transform.position = currentPos;
                }
            }
            else
            {
                Plane groundPlane = new Plane(Vector3.up, currentPos);
                Ray ray = _cam.ScreenPointToRay(Input.mousePosition);
                if (groundPlane.Raycast(ray, out float enter))
                {
                    Vector3 hitPoint = ray.GetPoint(enter) + _dragOffset;
                    Vector3 desiredPos = new Vector3(hitPoint.x, currentPos.y, hitPoint.z);
                    _selectedObject.transform.position = ClampAndResolvePosition(_selectedObject.transform, desiredPos);
                }
            }
        }

        if (Input.GetMouseButtonUp(0))
        {
            _isDragging = false;
            CameraController.IsDraggingObject = false;
        }
    }

    private void RebuildDosimeterGrid()
    {
        for (int i = 0; _spawnedDosimeters.Count > i; i++)
        {
            GameObject d = _spawnedDosimeters[i] as GameObject;
            if (d != null) Destroy(d);
        }
        _spawnedDosimeters.Clear();

        GameObject template = GameObject.Find("Dosimeters");
        if (template == null) template = DosimeterPrefab;
        if (template == null) return;

        Vector3 baseCenter = template.transform.position + new Vector3(2.2f, 0f, 0f);
        GameObject floor = GameObject.Find("Cube");
        if (floor != null)
        {
            Collider floorCol = floor.GetComponent<Collider>();
            if (floorCol != null)
            {
                baseCenter.x = Mathf.Clamp(baseCenter.x, floorCol.bounds.min.x + 2f, floorCol.bounds.max.x - 2f);
                baseCenter.z = Mathf.Clamp(baseCenter.z, floorCol.bounds.min.z + 2f, floorCol.bounds.max.z - 2f);
            }
        }

        float offset = (_gridCount - 1) * _gridSpacing * 0.5f;
        for (int x = 0; _gridCount > x; x++)
        {
            for (int z = 0; _gridCount > z; z++)
            {
                Vector3 pos = new Vector3(
                    baseCenter.x + (x * _gridSpacing - offset),
                    template.transform.position.y,
                    baseCenter.z + (z * _gridSpacing - offset)
                );

                GameObject created = Instantiate(template, pos, template.transform.rotation);
                created.name = "Dosimeter_Clone_" + (x * _gridCount + z + 1);
                created.transform.localScale = template.transform.localScale * _dosimeterSize;

                Collider col = created.GetComponent<Collider>();
                if (col == null)
                {
                    BoxCollider box = created.AddComponent<BoxCollider>();
                    box.size = new Vector3(1.2f, 1.5f, 1.2f);
                    box.center = new Vector3(0f, 0.7f, 0f);
                }

                var inter = created.GetComponent<RadiationInteractables>();
                if (inter == null) inter = created.AddComponent<RadiationInteractables>();
                inter.Type = InteractableType.DosimeterTarget;

                Transform sphereChild = created.transform.Find("Quadsphere.001");
                GameObject visualTarget = sphereChild != null ? sphereChild.gameObject : created;

                var vis = visualTarget.GetComponent<DosimeterVisualizer>();
                if (vis == null) vis = visualTarget.AddComponent<DosimeterVisualizer>();
                vis.Initialize(inter.DoseData);

                _spawnedDosimeters.Add(created);
            }
        }
    }

    private void InitStyles()
    {
        if (_stylesInitialized) return;

        _panelBgTex = MakeTex(2, 2, new Color(0.11f, 0.13f, 0.17f, 0.88f));
        _btnNormalTex = MakeTex(2, 2, new Color(0.20f, 0.24f, 0.30f, 1f));
        _btnHoverTex = MakeTex(2, 2, new Color(0.28f, 0.34f, 0.42f, 1f));
        _btnActiveTex = MakeTex(2, 2, new Color(0.14f, 0.56f, 0.78f, 1f));

        _panelStyle = new GUIStyle(GUI.skin.box) { normal = { background = _panelBgTex }, padding = new RectOffset(10, 10, 8, 8) };
        _headerStyle = new GUIStyle(GUI.skin.label) { fontSize = 12, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, normal = { textColor = new Color(0.55f, 0.85f, 1f, 1f) } };
        _labelStyle = new GUIStyle(GUI.skin.label) { fontSize = 12, normal = { textColor = new Color(0.92f, 0.94f, 0.96f, 1f) } };
        _buttonStyle = new GUIStyle(GUI.skin.button) { fontSize = 12, fontStyle = FontStyle.Bold, normal = { background = _btnNormalTex, textColor = Color.white }, hover = { background = _btnHoverTex, textColor = Color.white }, active = { background = _btnActiveTex, textColor = Color.white } };
        _activeButtonStyle = new GUIStyle(_buttonStyle) { normal = { background = _btnActiveTex, textColor = Color.white }, hover = { background = _btnActiveTex, textColor = Color.white } };
        _toggleStyle = new GUIStyle(GUI.skin.toggle) { fontSize = 12, normal = { textColor = Color.white }, onNormal = { textColor = new Color(0.55f, 0.85f, 1f, 1f) } };

        _stylesInitialized = true;
    }

    private Texture2D MakeTex(int width, int height, Color col)
    {
        Color[] pix = new Color[width * height];
        for (int i = 0; pix.Length > i; i++) pix[i] = col;
        Texture2D result = new Texture2D(width, height);
        result.SetPixels(pix);
        result.Apply();
        return result;
    }

    private void SelectPreset(int index)
    {
        _activeSceneIndex = index;
        _selectedObject = null;

        for (int i = 0; _spawnedDosimeters.Count > i; i++)
        {
            GameObject d = _spawnedDosimeters[i] as GameObject;
            if (d != null) Destroy(d);
        }
        _spawnedDosimeters.Clear();

        if (PresetController != null) PresetController.ActivatePreset(index);
        RefreshGasClouds();
    }

    private void OnGUI()
    {
        if (!_showUI || SimulationManager.Instance == null) return;
        InitStyles();

        float scale = Mathf.Max(0.45f, Mathf.Min(Screen.width / 1100f, Screen.height / 610f));
        GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(scale, scale, 1f));
        float virtualWidth = Screen.width / scale;
        float virtualHeight = Screen.height / scale;

        GUI.Box(new Rect(12, 12, 290, 128), "", _panelStyle);
        GUI.Label(new Rect(20, 16, 274, 20), "Debug Panel (H - Hide UI)", _headerStyle);

        float fps = 1.0f / Mathf.Max(_deltaTime, 0.0001f);
        float cpuMs = _deltaTime * 1000f;
        float memMb = Profiler.GetTotalAllocatedMemoryLong() / (1024f * 1024f);

        GUI.Label(new Rect(22, 38, 270, 20), "FPS: " + fps.ToString("F1") + " | CPU: " + cpuMs.ToString("F1") + " ms", _labelStyle);
        GUI.Label(new Rect(22, 58, 270, 20), "GPU: Instanced | RAM: " + memMb.ToString("F1") + " MB", _labelStyle);
        GUI.Label(new Rect(22, 78, 270, 20), "Particles: " + SimulationManager.Instance.Core.ActiveCount + " / " + SimulationManager.Instance.MaxParticles, _labelStyle);

        if (GUI.Button(new Rect(22, 104, 130, 25), _isPaused ? "Resume" : "Pause", _isPaused ? _activeButtonStyle : _buttonStyle))
            _isPaused = !_isPaused;

        if (GUI.Button(new Rect(162, 104, 130, 25), "Restart", _buttonStyle))
        {
            SimulationManager.Instance.Core.Clear();
            Object[] allObjects = FindObjectsOfType(typeof(RadiationInteractables));
            for (int i = 0; allObjects.Length > i; i++)
                (allObjects[i] as RadiationInteractables).ResetDose();
        }

        GUI.Box(new Rect(12, 148, 290, 245), "", _panelStyle);
        GUI.Label(new Rect(20, 152, 274, 20), "Emitter Controls", _headerStyle);

        GUI.Label(new Rect(22, 174, 270, 20), "Sim Speed: " + _simTimeScale.ToString("F1") + "x", _labelStyle);
        _simTimeScale = GUI.HorizontalSlider(new Rect(22, 194, 270, 16), _simTimeScale, 0.1f, 3.0f);

        GUI.Label(new Rect(22, 214, 270, 20), "Rate: " + SimulationManager.Instance.EmissionRate.ToString("F0") + " p/s", _labelStyle);
        SimulationManager.Instance.EmissionRate = GUI.HorizontalSlider(new Rect(22, 234, 270, 16), SimulationManager.Instance.EmissionRate, 10f, 1500f);

        GUI.Label(new Rect(22, 254, 270, 20), "Particle Speed: " + SimulationManager.Instance.ParticleSpeed.ToString("F1"), _labelStyle);
        SimulationManager.Instance.ParticleSpeed = GUI.HorizontalSlider(new Rect(22, 274, 270, 16), SimulationManager.Instance.ParticleSpeed, 1f, 25f);

        GUI.Label(new Rect(22, 294, 270, 20), "Cone Angle: " + SimulationManager.Instance.ConeAngle.ToString("F0"), _labelStyle);
        SimulationManager.Instance.ConeAngle = GUI.HorizontalSlider(new Rect(22, 314, 270, 16), SimulationManager.Instance.ConeAngle, 5f, 150f);

        if (GUI.Button(new Rect(22, 344, 86, 26), "Sphere", SimulationManager.Instance.Mode == EmitterMode.Sphere ? _activeButtonStyle : _buttonStyle))
            SimulationManager.Instance.Mode = EmitterMode.Sphere;
        if (GUI.Button(new Rect(114, 344, 86, 26), "Cone", SimulationManager.Instance.Mode == EmitterMode.Cone ? _activeButtonStyle : _buttonStyle))
            SimulationManager.Instance.Mode = EmitterMode.Cone;
        if (GUI.Button(new Rect(206, 344, 86, 26), "Beam", SimulationManager.Instance.Mode == EmitterMode.Beam ? _activeButtonStyle : _buttonStyle))
            SimulationManager.Instance.Mode = EmitterMode.Beam;

        GUI.Box(new Rect(12, 401, 290, 160), "", _panelStyle);
        GUI.Label(new Rect(20, 405, 274, 20), "Dosimeter Grid", _headerStyle);

        GUI.Label(new Rect(22, 427, 270, 20), "Grid: " + _gridCount + "x" + _gridCount + " | Step: " + _gridSpacing.ToString("F1") + " | Size: " + _dosimeterSize.ToString("F1"), _labelStyle);
        _gridCount = (int)GUI.HorizontalSlider(new Rect(22, 449, 270, 16), _gridCount, 1, 6);
        _gridSpacing = GUI.HorizontalSlider(new Rect(22, 471, 270, 16), _gridSpacing, 0.8f, 4.0f);
        _dosimeterSize = GUI.HorizontalSlider(new Rect(22, 493, 270, 16), _dosimeterSize, 0.2f, 2.0f);

        if (GUI.Button(new Rect(22, 520, 270, 26), "Build Dosimeter Grid", _buttonStyle))
            RebuildDosimeterGrid();

        float rx = virtualWidth - 302f;
        float ry = virtualHeight - 132f;
        GUI.Box(new Rect(rx, ry, 290, 120), "", _panelStyle);
        GUI.Label(new Rect(rx + 8, ry + 4, 274, 20), "Current Preset: Scene " + _activeSceneIndex, _headerStyle);

        if (GUI.Button(new Rect(rx + 10, ry + 30, 270, 25), "1. Walls of different thickness", _activeSceneIndex == 1 ? _activeButtonStyle : _buttonStyle))
            SelectPreset(1);
        if (GUI.Button(new Rect(rx + 10, ry + 60, 270, 25), "2. Mirror + 3 Magnets", _activeSceneIndex == 2 ? _activeButtonStyle : _buttonStyle))
            SelectPreset(2);
        if (GUI.Button(new Rect(rx + 10, ry + 90, 270, 25), "3. Rod & Secondary Emission", _activeSceneIndex == 3 ? _activeButtonStyle : _buttonStyle))
            SelectPreset(3);

        if (_selectedObject != null)
        {
            GUI.Box(new Rect(rx, 12, 290, 205), "", _panelStyle);
            GUI.Label(new Rect(rx + 8, 16, 274, 20), "Selected: " + _selectedObject.name, _headerStyle);
            GUI.Label(new Rect(rx + 12, 38, 266, 18), "Height: [R] Up / [F] Down | [Shift+Drag]", _labelStyle);

            if (GUI.Button(new Rect(rx + 10, 62, 130, 24), "Rotate -45 [Q]", _buttonStyle))
                _selectedObject.transform.Rotate(0f, -45f, 0f, Space.World);
            if (GUI.Button(new Rect(rx + 150, 62, 130, 24), "Rotate +45 [E]", _buttonStyle))
                _selectedObject.transform.Rotate(0f, 45f, 0f, Space.World);

            if (_selectedObject.Type == InteractableType.AbsorberWall)
            {
                GUI.Label(new Rect(rx + 12, 96, 266, 20), "Wall Thickness: " + _selectedObject.WallThickness.ToString("F2"), _labelStyle);
                _selectedObject.WallThickness = GUI.HorizontalSlider(new Rect(rx + 12, 116, 266, 16), _selectedObject.WallThickness, 0.2f, 5.0f);

                if (_initialScales.ContainsKey(_selectedObject))
                {
                    Vector3 initScale = (Vector3)_initialScales[_selectedObject];
                    _selectedObject.transform.localScale = new Vector3(initScale.x, initScale.y, initScale.z * _selectedObject.WallThickness);
                }

                GUI.Label(new Rect(rx + 12, 140, 266, 20), "Material Density: " + _selectedObject.MaterialDensity.ToString("F1"), _labelStyle);
                _selectedObject.MaterialDensity = GUI.HorizontalSlider(new Rect(rx + 12, 160, 266, 16), _selectedObject.MaterialDensity, 0.1f, 5.0f);
            }
            else if (_selectedObject.Type == InteractableType.Magnet)
            {
                _selectedObject.IsMagnetActive = GUI.Toggle(new Rect(rx + 12, 96, 266, 22), _selectedObject.IsMagnetActive, " Magnet Field Active", _toggleStyle);
                GUI.Label(new Rect(rx + 12, 124, 266, 20), "Magnetic Strength: " + _selectedObject.MagneticStrength.ToString("F1"), _labelStyle);
                _selectedObject.MagneticStrength = GUI.HorizontalSlider(new Rect(rx + 12, 144, 266, 16), _selectedObject.MagneticStrength, -30f, 30f);
            }
            else if (_selectedObject.Type == InteractableType.DosimeterTarget && _selectedObject.DoseData != null)
            {
                GUI.Label(new Rect(rx + 12, 96, 266, 20), "Accumulated Dose: " + _selectedObject.DoseData.CurrentDose.ToString("F1"), _labelStyle);
                string emitText = _selectedObject.EnableSecondaryEmission ? "Secondary Emission: ON" : "Secondary Emission: OFF";
                if (GUI.Button(new Rect(rx + 12, 126, 266, 26), emitText, _selectedObject.EnableSecondaryEmission ? _activeButtonStyle : _buttonStyle))
                    _selectedObject.EnableSecondaryEmission = !_selectedObject.EnableSecondaryEmission;
            }
            else if (_selectedObject.Type == InteractableType.GasCloud)
            {
                GUI.Label(new Rect(rx + 12, 96, 266, 20), "Slowdown Factor: " + _selectedObject.SlowdownFactor.ToString("F2"), _labelStyle);
                _selectedObject.SlowdownFactor = GUI.HorizontalSlider(new Rect(rx + 12, 116, 266, 16), _selectedObject.SlowdownFactor, 0.05f, 0.99f);
            }
        }
    }
}