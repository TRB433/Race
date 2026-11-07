using UnityEngine;
using System.Collections.Generic;
public class VehicleManager : MonoBehaviour
{

    [Header("Wheels")]
    [SerializeField] private GameObject[] wheelMeshes;
    [SerializeField] private WheelCollider[] wheelColliders;

    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        
    }

    // Update is called once per frame
    void Update()
    {
        
    }

    void LateUpdate(){
        for(int i = 0; i < wheelColliders.Length; i++){
            wheelColliders[i].GetWorldPose(
                out Vector3 position,
                out Quaternion rotation
            );
            wheelMeshes[i].transform.position = position;
            wheelMeshes[i].transform.rotation = rotation;
        }
    }
}
