using UnityEngine;

public class camera : MonoBehaviour
{
   public float speed = 5f;
    void Start()
    {
        
    }

  
    void Update()
    {
        move();
    }
    public void move()
    { float horizontalInput = Input.GetAxis("Horizontal");
        float verticalInput = Input.GetAxis("Vertical");
        Vector3 movement = new Vector3(horizontalInput, 0f, verticalInput);
        transform.Translate(movement * Time.deltaTime * speed,Space.World);
    }
}
