using UnityEngine;

[DisallowMultipleComponent]
public sealed class GemSpin : MonoBehaviour
{
    [SerializeField, Tooltip("Local Y-axis rotation speed in degrees per second.")]
    private float rotationSpeed = 55f;

    private void Update()
    {
        transform.Rotate(Vector3.up, rotationSpeed * Time.deltaTime, Space.Self);
    }
}
