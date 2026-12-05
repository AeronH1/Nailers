/******************************************************
*file: PlayerMovement.cs
*author: Abraham Lopez
*class: CS 4700 - Game Development

*assignmnet: program 4
*date last modified: 11/22/2026

*purpose: lets our character move with WASD
******************************************************/

using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(CharacterController))] 
public class PlayerMovement : MonoBehaviour
{
    [SerializeField] private InputActionAsset inputActions;
    [SerializeField] private float speed = 5f;
    [SerializeField] private float gravity = -9.81f;

    private CharacterController controller;
    private InputAction moveAction;
    private Vector3 velocity;


    //function: Awake
    //purpose: gets the CharacterController and finds the Player/Move input action
    private void Awake()
    {
        controller = GetComponent<CharacterController>();

        if (inputActions == null)
        {
            Debug.LogError("Input Actions asset has not been assigned");
            enabled = false;
            return;
        }

        moveAction = inputActions.FindAction("Player/Move", true);
    }

    //function: OnEnable
    //purpose: enables input actions when this component becomes active
    private void OnEnable()
    {
        if (inputActions != null)
        {
            inputActions.Enable();
        }
    }

    //function: OnDisable
    //purpose: disables input actions when this component becomes inactive
    private void OnDisable()
    {
        if (inputActions != null)
        {
            inputActions.Disable();
        }
    }

    //function: Update
    //purpose: update is called once per frame
    private void Update()
    {
        Vector2 input = moveAction.ReadValue<Vector2>();

        Vector3 move = new Vector3(input.x, 0f, input.y);

        if (move.magnitude > 1f)
        {
            move.Normalize();
        }

        controller.Move(move * speed * Time.deltaTime);

        if (controller.isGrounded && velocity.y < 0f)
        {
            velocity.y = -2f;
        }

        velocity.y += gravity * Time.deltaTime;
        controller.Move(velocity * Time.deltaTime);
    }

}