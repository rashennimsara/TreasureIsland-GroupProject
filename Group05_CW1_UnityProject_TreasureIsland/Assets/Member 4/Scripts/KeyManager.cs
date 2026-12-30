using UnityEngine;
using TMPro;

public class KeyManager : MonoBehaviour
{
    [Header("Key Settings")]
    public int totalKeys = 3;
    private int collectedKeys = 0;

    [Header("UI References")]
    public TMP_Text keyCounterText;

    private void Start()
    {
        UpdateKeyCounter();
    }

    public void CollectKey()
    {
        if (collectedKeys >= totalKeys)
            return;

        collectedKeys++;

        UpdateKeyCounter();

        Debug.Log("Key collected: " + collectedKeys);

        if (HasAllKeys())
        {
            Debug.Log("All keys collected! Cave puzzle unlocked.");
        }
    }

    private void UpdateKeyCounter()
    {
        if (keyCounterText != null)
        {
            keyCounterText.text =
                $"Keys: {collectedKeys}/{totalKeys}";
        }
    }

    public bool HasAllKeys()
    {
        return collectedKeys >= totalKeys;
    }
}