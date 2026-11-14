using UnityEngine;
using ApiDiBawahTanah.Grid;
using ApiDiBawahTanah.Fire;

namespace ApiDiBawahTanah.Clues
{
    public class CrackDecalManager : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private FireSimulator simulator;
        [SerializeField] private Material crackMaterial;
        [SerializeField] private float cellSize = 2.0f;
        [SerializeField] private float dryMoistureThreshold = 0.15f; // GDD 7.4

        private GameObject[] _crackDecals;
        private float _updateTimer = 0f;
        private const float UpdateInterval = 0.5f;

        private void Start()
        {
            if (simulator == null) simulator = UnityEngine.Object.FindAnyObjectByType<FireSimulator>();
            if (simulator != null && simulator.Grid != null)
            {
                InitializeDecals();
            }
        }

        private void Update()
        {
            if (simulator == null) simulator = UnityEngine.Object.FindAnyObjectByType<FireSimulator>();
            if (simulator == null || simulator.Grid == null) return;

            if (_crackDecals == null)
            {
                InitializeDecals();
            }

            _updateTimer += Time.deltaTime;
            if (_updateTimer >= UpdateInterval)
            {
                UpdateDecalVisibility();
                _updateTimer = 0f;
            }
        }

        private void InitializeDecals()
        {
            if (simulator == null || simulator.Grid == null) return;

            var grid = simulator.Grid;
            int total = grid.TotalCells;
            _crackDecals = new GameObject[total];

            var rootObj = new GameObject("VFX_Crack_Decals_Root");
            rootObj.transform.SetParent(transform);

            for (int x = 0; x < grid.Width; x++)
            {
                for (int z = 0; z < grid.Height; z++)
                {
                    CellType type = grid.GetCellType(x, z);
                    if (type == CellType.Canal) continue;

                    int idx = grid.GetIndex(x, z);
                    var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
                    quad.name = $"Crack_{x}_{z}";
                    quad.transform.SetParent(rootObj.transform);
                    quad.transform.position = new Vector3(x * cellSize, 0.08f, z * cellSize);
                    quad.transform.rotation = Quaternion.Euler(90f, Random.Range(0, 4) * 90f, 0f);
                    quad.transform.localScale = Vector3.one * (cellSize * 0.90f);

                    var col = quad.GetComponent<Collider>();
                    if (col != null) Destroy(col);

                    var rend = quad.GetComponent<Renderer>();
                    if (crackMaterial != null) rend.sharedMaterial = crackMaterial;

                    quad.SetActive(false);
                    _crackDecals[idx] = quad;
                }
            }
        }

        private void UpdateDecalVisibility()
        {
            var grid = simulator.Grid;
            int width = grid.Width;
            int height = grid.Height;

            for (int x = 0; x < width; x++)
            {
                for (int z = 0; z < height; z++)
                {
                    int idx = grid.GetIndex(x, z);
                    var quad = _crackDecals[idx];
                    if (quad == null) continue;

                    CellType type = grid.GetCellType(x, z);
                    float moisture = grid.GetMoisture(x, z);
                    float heat = grid.GetHeat(x, z);

                    // Retakan muncul jika tanah sangat kering (< 0.15) dan belum hangus total
                    bool shouldShow = (type != CellType.Canal && type != CellType.Trench) &&
                                      (moisture < dryMoistureThreshold) &&
                                      (heat < 1.0f);

                    if (quad.activeSelf != shouldShow)
                    {
                        quad.SetActive(shouldShow);
                    }
                }
            }
        }
    }
}
