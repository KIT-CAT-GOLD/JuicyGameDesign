using NUnit.Framework;
using UnityEngine;
using UnityEngine.Events;
using System.Collections.Generic;
using System.Linq;

public class WinZone : MonoBehaviour
{
    [SerializeField] private Analytics analytics;
    [SerializeField] private List<GameObject> requiredItems;
    private HashSet<GameObject> objectsInZone = new HashSet<GameObject>();
    public UnityEvent OnCompleted; 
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
            if (isRequired(collision.gameObject))
            {
                objectsInZone.Add(collision.gameObject);
                analytics?.RecordBoxDelivered(collision.gameObject.name);
                CheckCompletion(); 
            }
           
            Debug.Log("box in endzone"); 
        }
    }
    private void OnTriggerExit2D(Collider2D collision)
    {
        if (objectsInZone.Remove(collision.gameObject))
        {
            analytics?.LogGameEvent("Box_LeftEndzone", collision.gameObject.name);
        }
    }

    private bool isRequired(GameObject obj)
    {
        return requiredItems.Contains(obj); 
    }
    private void CheckCompletion()
    {
        if (requiredItems.All(obj => objectsInZone.Contains(obj)))
        {
            analytics?.LogGameEvent("Finished", "all boxes in endzone");
            // task complete
            analytics?.EndSession("Completed", () => OnCompleted?.Invoke());
        }
    }
}