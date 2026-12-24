using UnityEngine;

// Damage state of a Humvee: burnt paint, smoke and fire.
public class VehicleDamage : MonoBehaviour
{
    public Vector3 smokePoint = new Vector3(0, 1.5f, 1.3f);   // local position (engine bay)
    [HideInInspector] public bool damaged;

    public void Damage(bool fire)
    {
        if (damaged) return;
        damaged = true;
        // swap every painted part to the burnt material (tyres and dark parts stay)
        foreach (Renderer r in GetComponentsInChildren<Renderer>())
        {
            string n = r.sharedMaterial != null ? r.sharedMaterial.name : "";
            if (n.StartsWith("HV_Paint") || n == "HV_Glass" || n == "HV_Light" || n == "Sensor_Green")
                r.sharedMaterial = FX.I.burnedMat;
        }
        FX.SmokeColumn(transform, smokePoint, fire);
    }
}
