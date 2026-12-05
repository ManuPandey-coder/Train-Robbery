using UnityEngine;

public class DayAndNight : MonoBehaviour
{
    public Light Sun;
    public Material SkyboxMaterial;
    public float cycleDuration = 30f; 

    [Header("Day")]
    public Color dayZenith = new Color(0.5f, 0.9f, 0.98f);
     public Color dayHorizon = new Color(0.5f, 0.89f, 1f);
     public float dayIntensity = 1f;
    [Header("Night")]
    public Color nightZenith = new Color(0.01f, 0.01f, 0.07f);
    public Color nightHorizon = new Color(0.05f, 0.05f, 0.2f);
     public float nightIntensity = 0.05f;


     private float timer;

    // Update is called once per frame
    void Update()
    {
        timer += (Time.deltaTime)%cycleDuration;
       float angle = (timer / cycleDuration) * 360f;
    float t = Mathf.PingPong(timer / cycleDuration * 2f, 1f); // Transition from day to night in the first half, then back to day
        Sun.transform.rotation = Quaternion.Euler(angle , 0f, 0f);
        Sun.intensity = Mathf.Lerp(dayIntensity, nightIntensity, t);

          if (SkyboxMaterial != null)
        {
            SkyboxMaterial.SetColor("_ZenithColor", Color.Lerp(dayZenith, nightZenith, t));
            SkyboxMaterial.SetColor("_HorizonColor", Color.Lerp(dayHorizon, nightHorizon, t));
            SkyboxMaterial.SetFloat("_Atmosphere", Mathf.Lerp(0.05f, 1f, t));
             SkyboxMaterial.SetFloat("_EnableStars", Mathf.Lerp(0f, 1f, t));
        }
    }
}
