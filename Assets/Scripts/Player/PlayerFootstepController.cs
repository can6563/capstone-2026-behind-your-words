using UnityEngine;

public class PlayerFootstepController : MonoBehaviour
{
    [SerializeField] private AudioSource audioSource;

    // �ȱ�/�ٱ� �Ҹ�
    [SerializeField] private AudioClip woodWalkClip;
    [SerializeField] private AudioClip woodRunClip;
    [SerializeField] private AudioClip concreteWalkClip;
    [SerializeField] private AudioClip concreteRunClip;
    [SerializeField] private AudioClip grassWalkClip;
    [SerializeField] private AudioClip grassRunClip;

    private CapsuleCollider capsule;
    private Rigidbody rb;

    private float footstepTimer = 0f;
    private float walkInterval = 0.5f;   // �ȱ��� �� ���� (��)
    private float runInterval = 0.3f;

    public bool isRunning;
    public bool isMoving;
    private void Update()
    {
        float speed = rb.velocity.magnitude;
        isMoving = speed > 0.2f;   // ���� ���� �������� ����
        isRunning = speed > 7f;    // ���ϴ� ���ذ����� ����

        if (isMoving)
        {
            footstepTimer += Time.deltaTime;

            float interval = isRunning ? runInterval : walkInterval;

            if (footstepTimer >= interval)
            {
                PlayFootstep();   // ���� ���ݸ��� �߰��� �Ҹ� ȣ��
                footstepTimer = 0f;
            }
        }
        else
        {
            footstepTimer = 0f; // ���߸� Ÿ�̸� �ʱ�ȭ
        }
    }

    private void Awake()
    {
        rb = GetComponent<Rigidbody>();
        capsule = GetComponent<CapsuleCollider>();
    }

    // �ִϸ��̼� �̺�Ʈ���� ȣ��
    public void PlayFootstep()
    {
        if (!isMoving) return;

        string groundTag = GetGroundTag();
        AudioClip clip = null;

        // 바닥 태그별 클립. 태그가 Wood/Concrete가 아니면(대부분 맵 바닥은 태그 미설정) 잔디 소리로 폴백 → 항상 들림.
        if (isRunning)
        {
            if (groundTag == "Wood") clip = woodRunClip;
            else if (groundTag == "Concrete") clip = concreteRunClip;
            else clip = grassRunClip;       // Ground 및 미설정 = 잔디
        }
        else
        {
            if (groundTag == "Wood") clip = woodWalkClip;
            else if (groundTag == "Concrete") clip = concreteWalkClip;
            else clip = grassWalkClip;
        }

        Debug.Log($"[Footstep] move={isMoving} run={isRunning} tag={groundTag} clip={(clip != null ? clip.name : "null")} src={(audioSource != null)} vol={(audioSource != null ? audioSource.volume : -1f)}");
        if (clip != null && audioSource != null)
            audioSource.PlayOneShot(clip);
    }


    private string GetGroundTag()
    {
        RaycastHit hit;
        if (Physics.Raycast(transform.position, Vector3.down, out hit, capsule.bounds.extents.y + 0.2f))
        {
            return hit.collider.tag;
        }
        return "Default";
    }
}
