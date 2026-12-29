using UnityEngine;

namespace GazeOfTheKeeper
{
    /// <summary>
    /// Lightweight ocean wave animation combining gentle vertical swell
    /// and slow UV texture scrolling for mobile VR performance.
    /// </summary>
    public class OceanWaveAnimator : MonoBehaviour
    {
        [Header("Wave Motion")]
        public float waveAmplitude = 0.06f;
        public float waveFrequency = 0.65f;
        public Vector2 uvScrollSpeed = new Vector2(0.012f, 0.008f);

        private Vector3 initialPosition;
        private Renderer oceanRenderer;
        private Material oceanMaterial;
        private Vector2 currentOffset;

        private void Awake()
        {
            initialPosition = transform.position;
            oceanRenderer = GetComponent<Renderer>();
            if (oceanRenderer != null)
            {
                oceanMaterial = oceanRenderer.material;
                if (oceanMaterial != null && oceanMaterial.HasProperty("_MainTex"))
                {
                    currentOffset = oceanMaterial.mainTextureOffset;
                }
            }
        }

        private void Update()
        {
            float swell = Mathf.Sin(Time.time * waveFrequency * Mathf.PI * 2f) * waveAmplitude;
            transform.position = new Vector3(initialPosition.x, initialPosition.y + swell, initialPosition.z);

            if (oceanMaterial != null && oceanMaterial.HasProperty("_MainTex"))
            {
                currentOffset += uvScrollSpeed * Time.deltaTime;
                currentOffset.x = Mathf.Repeat(currentOffset.x, 1f);
                currentOffset.y = Mathf.Repeat(currentOffset.y, 1f);
                oceanMaterial.mainTextureOffset = currentOffset;
            }
        }
    }
}
