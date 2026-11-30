using UnityEngine;

[DisallowMultipleComponent, RequireComponent(typeof(CarryableItem)), DefaultExecutionOrder(10)]
public sealed class TrainCargo : MonoBehaviour
{
    [SerializeField, Min(1)] private int saleValue = 100;
    [SerializeField, HideInInspector] private bool sold;
    private ClimbableSurface train;
    private Rigidbody trainBody,body;
    private Vector3 trainLocalPoint;
    private Quaternion trainLocalRotation;
    private bool parked;
    public int SaleValue => saleValue;
    public bool Sold => sold;
    public bool IsParkedOnTrain => parked;
    public ClimbableSurface Train => train;
    public void Configure(int value)
    {
        saleValue=Mathf.Max(1,value);sold=false;
        body=GetComponent<Rigidbody>();train=GetComponentInParent<ClimbableSurface>();
        if(train!=null)
        {
            trainBody=train.GetComponent<Rigidbody>();trainLocalPoint=train.transform.InverseTransformPoint(transform.position);
            trainLocalRotation=Quaternion.Inverse(train.transform.rotation)*transform.rotation;parked=true;
            // Two Rigidbody interpolators cannot share a transform hierarchy.
            // Follow the train in physics space as an independent kinematic body.
            transform.SetParent(null,true);
        }
        if(body!=null){body.interpolation=RigidbodyInterpolation.Interpolate;body.position=transform.position;body.rotation=transform.rotation;}
    }
    private void FixedUpdate()
    {
        if(!parked)return;
        if(train==null || trainBody==null){Destroy(gameObject);return;}
        Vector3 point=trainBody.position+trainBody.rotation*trainLocalPoint;
        body.MovePosition(point+train.GetVelocityAtPoint(point)*Time.fixedDeltaTime);
        body.MoveRotation(trainBody.rotation*trainLocalRotation);
    }
    public void LeaveTrain()
    {
        // A stolen crate must survive after its original train leaves the map.
        parked=false;train=null;trainBody=null;
        transform.SetParent(null,true);
        body=GetComponent<Rigidbody>();
        if(body!=null){body.position=transform.position;body.rotation=transform.rotation;body.interpolation=RigidbodyInterpolation.Interpolate;}
    }
    public bool MarkSold()
    {
        if(sold)return false;
        sold=true;
        foreach(var collider in GetComponentsInChildren<Collider>())collider.enabled=false;
        Destroy(gameObject);return true;
    }
}
