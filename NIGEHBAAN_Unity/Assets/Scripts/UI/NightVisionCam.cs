using UnityEngine;

// Put on a camera. While this component is enabled, the camera's finished image is passed
// through the night-vision shader (OnRenderImage is the Built-in pipeline's post-effect hook).
// VisionModes turns it on and off per camera.
[RequireComponent(typeof(Camera))]
public class NightVisionCam : MonoBehaviour
{
    public static Material material;        // created by VisionModes from the NightVision shader

    void OnRenderImage(RenderTexture src, RenderTexture dst)
    {
        if (material != null) Graphics.Blit(src, dst, material);
        else Graphics.Blit(src, dst);
    }
}
