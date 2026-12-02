using UnityEngine;

public class CameraController : MonoBehaviour
{
    public GameObject player;
    private Vector3 offset;

    void Start()
    {
        offset = transform.position - player.transform.position;
    }

    void LateUpdate()
    {
        // Player dihancurkan saat kalah; cegah MissingReferenceException
        if (player != null)
            transform.position = player.transform.position + offset;
    }
}
