using UnityEngine;
using Unity.Cinemachine;

public class CameraController : MonoBehaviour
{
    [SerializeField] private TargetSelector targetSelector;
    [SerializeField] private CinemachineCamera [] cameras;

    private void OnEnable(){
        targetSelector.TargetChanged += SwitchCamera;
        SwitchCamera(targetSelector.CurrentIndex);
    }

    private void OnDisable(){
        targetSelector.TargetChanged -= SwitchCamera;
    }

    private void SwitchCamera(int index){
        if (index < 0 || index >= cameras.Length)   return;
        for(int i=0; i< cameras.Length;i++){
            cameras[i].Priority = (i==index)?20:0;
        }
    }   
}
