using UnityEngine;
using System.Collections;

public class CameraFreeRoam : MonoBehaviour {
	
	float rotX, rotY,
	 	  sensitivity = 10f,
 		  speed = 200f;
 	bool _unlocked;
	Rigidbody rb;
	
	void OnGUI(){
		GUI.Label(new Rect(10,10,500,500), " Look: Mouse \n Movement: W,A,S,D \n Move Up: Spacebar \n Shoot: Left CTRL \n Show/Hide Mouse: ESC");
	}

	void Start(){
		rb = GetComponent<Rigidbody>();
		Cursor.lockState = CursorLockMode.Locked;
		Cursor.visible = false;
	}

	void Update(){
		if(!_unlocked){
			Cursor.lockState = CursorLockMode.Locked;
			Cursor.visible = false;
			rotX += Input.GetAxis("Mouse X") * sensitivity;
			rotY += Input.GetAxis("Mouse Y") * sensitivity;
			
			rotY = Mathf.Clamp (rotY, -90f, 90); 
			transform.localEulerAngles = new Vector3(-rotY,rotX,0);
		}
		
		if(Input.GetKeyDown(KeyCode.Escape)){
			_unlocked = !_unlocked;
			Cursor.lockState = CursorLockMode.None;
			Cursor.visible = true;
		}
	}

	void FixedUpdate () {
		if(rb == null) return;
		float horizontal = Input.GetAxis("Horizontal") * speed * Time.deltaTime;
		float vertical = Input.GetAxis("Vertical") * speed * Time.deltaTime;
		float jump = Input.GetAxis("Jump") * speed * Time.deltaTime;

		rb.AddForce(transform.forward * vertical);
		rb.AddForce(transform.right * horizontal);
		rb.AddForce(transform.up * jump);

		if(horizontal == 0 && vertical == 0 && jump == 0){
			if(rb.linearVelocity.magnitude > 0)
			{
				rb.linearVelocity *= 0.9f;
			}
		}

	}
}