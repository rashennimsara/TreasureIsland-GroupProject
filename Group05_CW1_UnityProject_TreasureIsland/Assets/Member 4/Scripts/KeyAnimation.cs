using UnityEngine;

public class KeyAnimation : MonoBehaviour
{
    public float rotationSpeed = 90f;
    public float floatSpeed = 2f;
    public float floatHeight = 0.2f;

    private Vector3 startPosition;

    private void Start()
    {
        startPosition = transform.localPosition;
    }

    private void Update()
    {
        transform.Rotate(
            Vector3.up * rotationSpeed * Time.deltaTime
        );

        float offset =
            Mathf.Sin(Time.time * floatSpeed) * floatHeight;

        transform.localPosition =
            startPosition + Vector3.up * offset;
    }
}