using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class Warehouse : MonoBehaviour, IInteractable
{
    [Header("Reward Settings")]
    public ItemData rewardItemData;

    [Header("Operation Settings")]
    public float requiredTime = 15f;
    public float decayRate = 0.1f;
    public float standDistance = 1.2f;

    [Header("UI References")]
    public Slider progressBar;
    public TMP_Text progressText;

    [HideInInspector] public bool isBeingOperated = false;
    [HideInInspector] public bool isCompleted = false;
    [HideInInspector] public float speedMultiplier = 1f;

    private float currentProgress = 0f;
    private PlayerMovement player;
    private ItemManager itemManager;

    private void Start()
    {
        if (progressBar != null)
            progressBar.gameObject.SetActive(false);

        if (progressText != null)
            progressText.text = "";
    }

    private void Update()
    {
        if (isCompleted)
            return;

        if (isBeingOperated)
        {
            currentProgress += Time.deltaTime * speedMultiplier;

            if (Time.frameCount % 60 == 0)
                Debug.Log("🚨 [Monster Alert] 괴물이 레버 소리를 듣고 당신에게 달려옵니다!!");

            if (currentProgress >= requiredTime)
                CompleteOperation();
        }
        else if (currentProgress > 0f)
        {
            currentProgress -= decayRate * Time.deltaTime;
            if (currentProgress < 0f)
                currentProgress = 0f;
        }

        UpdateUI();
    }
    public void Interact(ItemManager playerItemManager)
    {
        if (isCompleted || isBeingOperated) return;

        PlayerMovement p = playerItemManager.GetComponent<PlayerMovement>();
        if (p != null)
        {
            StartOperation(p);

            // 💡 [여기에 한 줄 추가] 작동 시작하면, ItemManager에게 현재 창고가 나라고 알려줌!
            playerItemManager.currentWarehouse = this;
        }
    }
    public void StartOperation(PlayerMovement p)
    {
        if (isCompleted)
            return;

        isBeingOperated = true;
        player = p;
        itemManager = player != null ? player.GetComponent<ItemManager>() : null;

        Vector3 dirToPlayer = (player.transform.position - transform.position).normalized;
        dirToPlayer.y = 0f;

        Vector3 snapPosition = transform.position + (dirToPlayer * standDistance);
        snapPosition.y = player.transform.position.y;

        player.TeleportTo(snapPosition);
        player.isOperating = true;
        player.operateTarget = transform;

        if (progressBar != null)
            progressBar.gameObject.SetActive(true);
    }

    public void StopOperation()
    {
        if (!isBeingOperated)
            return;

        isBeingOperated = false;

        if (player != null)
        {
            player.isOperating = false;
            player.operateTarget = null;
        }

        if (progressBar != null)
            progressBar.gameObject.SetActive(false);
    }

    private void CompleteOperation()
    {
        isCompleted = true;
        currentProgress = requiredTime;
        StopOperation();

        if (itemManager != null && rewardItemData != null)
        {
            bool added = itemManager.TryAddItem(rewardItemData);
            if (added)
                Debug.Log($"🎉 [Success] {rewardItemData.itemName}를 획득했습니다! 엔딩에 한 걸음 다가갔습니다.");
            else
                Debug.LogWarning($"{rewardItemData.itemName}를 획득하지 못했습니다. (중복이거나 인벤토리 제한)");
        }

        UpdateUI();
    }

    private void UpdateUI()
    {
        if (progressBar != null)
            progressBar.value = currentProgress / requiredTime;

        if (progressText != null)
        {
            if (isBeingOperated)
            {
                float percent = (currentProgress / requiredTime) * 100f;
                progressText.text = $"{Mathf.FloorToInt(percent)}%";
            }
            else
            {
                progressText.text = "";
            }
        }
    }
}
