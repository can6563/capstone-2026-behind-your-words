using UnityEngine;

public class ThrowController : MonoBehaviour
{
    [Header("Throw Physics")]
    public float throwForce = 8f;           // 힘을 8 정도로 낮췄습니다. (아까 너무 세다고 하셔서요!)
    public float upwardAngle = 0.1f;        // 위로 살짝 띄우는 정도 (너무 높으면 이상하게 보입니다)

    [Header("Aiming Visuals")]
    public GameObject landingMarker;
    public LayerMask collisionMask;

    private void Start()
    {
        if (landingMarker != null) landingMarker.SetActive(false);
    }

    // 카메라 정면 방향을 가져오는 헬퍼 함수
    private Vector3 GetThrowDirection()
    {
        // 메인 카메라의 정면 방향을 기준으로 잡습니다.
        Vector3 camForward = Camera.main.transform.forward;
        // 위아래 각도를 살짝 보정합니다.
        return (camForward + Vector3.up * upwardAngle).normalized;
    }

    public void DrawTrajectory()
    {
        if (landingMarker == null) return;

        Vector3 throwDirection = GetThrowDirection();
        Vector3 initialVelocity = throwDirection * throwForce;

        Vector3 currentPos = transform.position;
        Vector3 nextPos;

        float timeStep = 0.1f;
        float maxTime = 2f;

        bool hitSomething = false;

        for (float t = 0; t < maxTime; t += timeStep)
        {
            nextPos = transform.position + (initialVelocity * t) + (Physics.gravity * 0.5f * t * t);

            if (Physics.Linecast(currentPos, nextPos, out RaycastHit hit, collisionMask))
            {
                landingMarker.SetActive(true);
                landingMarker.transform.position = hit.point + hit.normal * 0.05f;
                landingMarker.transform.rotation = Quaternion.LookRotation(hit.normal) * Quaternion.Euler(90, 0, 0);
                hitSomething = true;
                break;
            }
            currentPos = nextPos;
        }

        if (!hitSomething) landingMarker.SetActive(false);
    }

    public void ThrowItem(GameObject prefabToThrow)
    {
        if (prefabToThrow == null) return;

        CancelAim();

        GameObject projectile = Instantiate(prefabToThrow, transform.position, transform.rotation);
        Rigidbody rb = projectile.GetComponent<Rigidbody>();

        if (rb != null)
        {
            // 이제 내가 보고 있는(카메라 정면) 방향으로 정확히 날아갑니다!
            Vector3 throwDirection = GetThrowDirection();
            rb.AddForce(throwDirection * throwForce, ForceMode.Impulse);
            rb.AddTorque(new Vector3(Random.Range(-5f, 5f), Random.Range(-5f, 5f), Random.Range(-5f, 5f)), ForceMode.Impulse);
        }
    }

    public void CancelAim()
    {
        if (landingMarker != null) landingMarker.SetActive(false);
    }
}