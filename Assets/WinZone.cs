using UnityEngine;

public class WinZone : MonoBehaviour
{
    [SerializeField] private Analytics analytics; 
    static private WinZone instance;
    static public WinZone Instance
    {
        get
        {
            if (instance == null)
            {
                Debug.LogError("No WinZone");
            }
            return instance;
        }
    }

   

    void Awake()
    {
        if (instance != null)
        {
            Destroy(this.gameObject);
        }
        else
        {
            instance = this;
        }
    }

    void OnTriggerEnter2D(Collider2D collision)
    {
        Debug.Log("Collision in the end zone"); 
        if (collision.CompareTag("box"))
        {
            // task complete
            analytics?.EndSession();
            Debug.Log("box in endzone"); 
        }
    }
}