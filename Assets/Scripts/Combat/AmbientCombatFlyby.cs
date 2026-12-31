using UnityEngine;

/// <summary>
/// Atmospheric Distant Attack Gunship Flybys (zero runtime GC, WebGL-cheap):
/// Sweeps low-poly combat gunship silhouettes high across the smoky war-zone sunset skyline
/// with rapidly spinning main + tail rotors and occasional drifting bright decoy flares!
/// Purely atmospheric spectacle — never collides with the player.
/// </summary>
public class AmbientCombatFlyby : MonoBehaviour
{
    [SerializeField] private Transform playerRef;
    [SerializeField] private GameObject gunshipPrefab;
    [SerializeField] private Material flareMat;
    [SerializeField] private float minPassInterval = 4.2f;
    [SerializeField] private float maxPassInterval = 7.8f;

    private struct ActiveHeli
    {
        public GameObject root;
        public Transform mainRotor;
        public Transform tailRotor;
        public Vector3 startPos;
        public Vector3 endPos;
        public float elapsed;
        public float duration;
        public float nextFlareT;
        public bool active;
    }

    private struct DecoyFlare
    {
        public GameObject go;
        public Vector3 velocity;
        public float elapsed;
        public float duration;
        public bool active;
    }

    private ActiveHeli[] helis;
    private DecoyFlare[] flares;
    private float nextPassTimer;

    public void Configure(Transform player, GameObject heliPrefab, Material decoyFlareMat)
    {
        playerRef = player;
        gunshipPrefab = heliPrefab;
        flareMat = decoyFlareMat;
    }

    private void Awake()
    {
        if (gunshipPrefab == null)
            return;

        GameObject poolRoot = new GameObject("AmbientFlybyPool");
        DontDestroyOnLoad(poolRoot);

        helis = new ActiveHeli[2];
        for (int i = 0; i < helis.Length; i++)
        {
            GameObject h = Instantiate(gunshipPrefab, poolRoot.transform);
            h.name = $"AmbientGunship_{i}";
            h.transform.localScale = Vector3.one * 1.45f;
            foreach (var r in h.GetComponentsInChildren<Renderer>(true))
            {
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
            }
            h.SetActive(false);

            Transform mr = FindDeep(h.transform, "Heli_MainRotor");
            Transform tr = FindDeep(h.transform, "Heli_TailRotor");
            helis[i] = new ActiveHeli { root = h, mainRotor = mr, tailRotor = tr, active = false };
        }

        flares = new DecoyFlare[8];
        for (int i = 0; i < flares.Length; i++)
        {
            GameObject fl = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Destroy(fl.GetComponent<Collider>());
            fl.name = $"GunshipFlare_{i}";
            fl.transform.SetParent(poolRoot.transform, false);
            var mr = fl.GetComponent<MeshRenderer>();
            if (flareMat != null) mr.sharedMaterial = flareMat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            fl.SetActive(false);
            flares[i] = new DecoyFlare { go = fl, active = false };
        }

        // Launch an immediate opening gunship sweep across the smoky sky ~1.2s in so the battlefield feels alive right away!
        nextPassTimer = 1.15f;
    }

    private void Update()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f || helis == null) return;

        if (playerRef == null && Camera.main != null)
            playerRef = Camera.main.transform;
        if (playerRef == null) return;

        nextPassTimer -= dt;
        if (nextPassTimer <= 0f)
        {
            SpawnGunshipPass();
            nextPassTimer = Random.Range(minPassInterval, maxPassInterval);
        }

        Camera cam = Camera.main;

        for (int i = 0; i < helis.Length; i++)
        {
            if (!helis[i].active) continue;
            helis[i].elapsed += dt;
            float t = helis[i].elapsed / helis[i].duration;
            if (t >= 1f)
            {
                helis[i].active = false;
                helis[i].root.SetActive(false);
                continue;
            }

            Vector3 pos = Vector3.Lerp(helis[i].startPos, helis[i].endPos, t);
            pos.y += Mathf.Sin(t * Mathf.PI * 2f) * 1.4f;
            helis[i].root.transform.position = pos;

            // Spin main & tail rotors rapidly
            if (helis[i].mainRotor != null)
                helis[i].mainRotor.Rotate(0f, 0f, 1380f * dt, Space.Self);
            if (helis[i].tailRotor != null)
                helis[i].tailRotor.Rotate(1900f * dt, 0f, 0f, Space.Self);

            // Pop glowing countermeasure decoy flares across the sky!
            if (t >= helis[i].nextFlareT && t < 0.78f)
            {
                helis[i].nextFlareT += 0.14f;
                SpawnFlare(pos + new Vector3(0f, -0.8f, 0f));
            }
        }

        for (int i = 0; i < flares.Length; i++)
        {
            if (!flares[i].active) continue;
            flares[i].elapsed += dt;
            float t = flares[i].elapsed / flares[i].duration;
            if (t >= 1f)
            {
                flares[i].active = false;
                flares[i].go.SetActive(false);
                continue;
            }

            flares[i].velocity.y -= 6.5f * dt;
            flares[i].go.transform.position += flares[i].velocity * dt;
            float s = Mathf.Lerp(2.4f, 0.5f, t);
            flares[i].go.transform.localScale = Vector3.one * s;
            if (cam != null)
                flares[i].go.transform.rotation = cam.transform.rotation;
        }
    }

    private void SpawnGunshipPass()
    {
        for (int i = 0; i < helis.Length; i++)
        {
            if (helis[i].active) continue;
            bool leftToRight = (i % 2 == 0) ? (Random.value > 0.35f) : (Random.value > 0.65f);
            float zAhead = playerRef.position.z + Random.Range(95f, 145f);
            float altY = Random.Range(32f, 44f);

            Vector3 sPos = new Vector3(leftToRight ? -92f : 92f, altY, zAhead + Random.Range(-10f, 18f));
            Vector3 ePos = new Vector3(leftToRight ? 92f : -92f, altY + Random.Range(-4f, 5f), zAhead - Random.Range(12f, 28f));

            Vector3 dir = (ePos - sPos).normalized;
            helis[i].active = true;
            helis[i].startPos = sPos;
            helis[i].endPos = ePos;
            helis[i].elapsed = 0f;
            helis[i].duration = Random.Range(4.8f, 6.4f);
            helis[i].nextFlareT = 0.24f;
            helis[i].root.transform.position = sPos;
            // Blender -Y nose exports to Unity +Z with axis_forward='-Z' -> LookRotation(dir) flies 100% NOSE-FIRST in aggressive attack pitch!
            helis[i].root.transform.rotation = Quaternion.LookRotation(dir, Vector3.up) * Quaternion.Euler(11f, 0f, leftToRight ? -12f : 12f);
            helis[i].root.SetActive(true);
            break;
        }
    }

    private void SpawnFlare(Vector3 pos)
    {
        for (int i = 0; i < flares.Length; i++)
        {
            if (flares[i].active) continue;
            flares[i].active = true;
            flares[i].elapsed = 0f;
            flares[i].duration = Random.Range(1.4f, 2.2f);
            flares[i].velocity = new Vector3(Random.Range(-4f, 4f), Random.Range(-2f, 1f), Random.Range(-6f, 2f));
            flares[i].go.transform.position = pos;
            flares[i].go.SetActive(true);
            break;
        }
    }

    private static Transform FindDeep(Transform parent, string targetName)
    {
        foreach (Transform t in parent.GetComponentsInChildren<Transform>(true))
            if (t.name == targetName) return t;
        return null;
    }
}
