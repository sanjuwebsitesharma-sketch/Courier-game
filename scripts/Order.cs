public enum ParcelType { Standard = 0, Fragile = 1, Express = 2 }

// One parcel job for one house.
public class Order
{
    public House house;
    public ParcelType type;
    public int baseReward;
    public float timeLimit;      // Express only (starts when picked up)
    public float timeLeft;
    public float health = 100f;  // Fragile only
    public bool pickedUp;
    public bool done;
    public bool Late { get { return type == ParcelType.Express && timeLeft <= 0f; } }
}
