using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using TMPro;

public class KeyPickup : MonoBehaviour
{
    [Header("References")]
    public Transform playerRoot;
    public KeyManager keyManager;
    public TMP_Text interactionText;

    [Header("Collection Effects")]
    public GameObject collectEffect;

    private HashSet<Collider> playerColliders =
        new HashSet<Collider>();

    private bool activated = false;

    private void Start()
    {
        if (interactionText != null)
        {
            interactionText.text = "Press E to collect key";
            interactionText.gameObject.SetActive(false);
        }
    }

    // Check whether the detected object is the player
    private bool IsPlayer(Collider other)
    {
        if (playerRoot != null)
        {
            return other.transform == playerRoot ||
                   other.transform.IsChildOf(playerRoot);
        }

        return other.CompareTag("Player") ||
               (other.attachedRigidbody != null &&
                other.attachedRigidbody.CompareTag("Player"));
    }

    // Display message when player approaches the key
    private void OnTriggerEnter(Collider other)
    {
        if (activated || !IsPlayer(other))
            return;

        playerColliders.Add(other);

        if (interactionText != null)
        {
            interactionText.gameObject.SetActive(true);
        }

        Debug.Log("Player detected near golden key!");
    }

    // Hide message when player leaves the area
    private void OnTriggerExit(Collider other)
    {
        if (!IsPlayer(other))
            return;

        playerColliders.Remove(other);

        if (playerColliders.Count == 0 &&
            interactionText != null)
        {
            interactionText.gameObject.SetActive(false);
        }
    }

    // Check keyboard input
    private void Update()
    {
        if (activated || playerColliders.Count == 0)
            return;

        if (Keyboard.current == null)
            return;

        if (Keyboard.current.eKey.wasPressedThisFrame)
        {
            CollectGoldenKey();
        }
    }

    // Collect the golden key
    private void CollectGoldenKey()
    {
        if (keyManager == null)
        {
            Debug.LogWarning("Key Manager is not assigned!");
            return;
        }

        if (keyManager.HasAllKeys())
            return;

        activated = true;

        // Update the key counter
        keyManager.CollectKey();

        // Spawn golden particle effect
        if (collectEffect != null)
        {
            Instantiate(
                collectEffect,
                transform.position,
                Quaternion.identity
            );
        }

        // Hide interaction message
        if (interactionText != null)
        {
            interactionText.gameObject.SetActive(false);
        }

        Debug.Log("Golden key collected!");

        // Disable the collected key
        gameObject.SetActive(false);
    }
}