using UnityEngine;

namespace VisualNovel
{
    /// <summary>월드 아이템이 눈에 띄게 천천히 회전 + 위아래로 둥둥(연출). 줍기/콜라이더와 무관.</summary>
    public class ItemSpin : MonoBehaviour
    {
        public float spinDegPerSec = 60f;
        public float bobAmplitude = 0.15f;
        public float bobSpeed = 2f;

        Vector3 basePos;
        float t;

        void Start() { basePos = transform.position; }

        void Update()
        {
            t += Time.deltaTime;
            transform.Rotate(Vector3.up, spinDegPerSec * Time.deltaTime, Space.World);
            transform.position = basePos + Vector3.up * (Mathf.Sin(t * bobSpeed) * bobAmplitude);
        }
    }
}
