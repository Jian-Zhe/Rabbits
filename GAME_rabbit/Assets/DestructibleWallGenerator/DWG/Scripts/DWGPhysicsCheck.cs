using UnityEngine;
using System.Collections;

public class DWGPhysicsCheck : MonoBehaviour {

	private float timer;
	private bool sleeping;
	private Rigidbody rb;

	void Awake(){
		rb = GetComponent<Rigidbody>();
	}

	void FixedUpdate(){
		if(rb == null) return;
		if(rb.IsSleeping()){ // Check if the rigidbody attached to this obeject is in a Sleep state
			if(!sleeping){ // If sleeping bool is false continue
				timer += Time.deltaTime; // Start the timer using deltatime
				if(timer > 2){ // If the timer is over 2 seconds continue
					rb.isKinematic = true; // Set the rigidbody to isKinematic, this sets the rigidbody to ignore physics
					sleeping = true; // Sleeping is now true
					timer = 0; // Reset the timer
				}
			}
		} else { // If the rigidbody is NOT asleep continue
			sleeping = false; // Sleeping is now false
			timer = 0; // Reset the timer
		}
	}
}
