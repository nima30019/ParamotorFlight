using UnityEngine;

public class FloatingObject : MonoBehaviour
{
    [SerializeField] private float bobAmplitude = 0.28f;
    [SerializeField] private float bobFrequency = 1.6f;
    [SerializeField] private float rotateSpeedY = 0f;

    private Vector3 startLocalPos;
    private float phaseOffset;

    public void Configure(float amp, float freq, float rotY = 0f)
    {
        bobAmplitude = amp;
        bobFrequency = freq;
        rotateSpeedY = rotY;
    }

    private void OnEnable()
    {
        startLocalPos = transform.localPosition;
        phaseOffset = Random.Range(0f, Mathf.PI * 2f);
    }

    private void Update()
    {
        if (bobAmplitude > 0.001f)
        {
            Vector3 p = startLocalPos;
            p.y += Mathf.Sin(Time.time * bobFrequency + phaseOffset) * bobAmplitude;
            transform.localPosition = p;
        }

        if (Mathf.Abs(rotateSpeedY) > 0.01f)
        {
            transform.Rotate(0f, rotateSpeedY * Time.deltaTime, 0f, Space.Self);
        }
    }
}
