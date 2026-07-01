using UnityEngine;
using System.Collections;
using System.Collections.Generic;

public class PartyManager : MonoBehaviour
{
    private const float REMOVAL_ANIMATION_DURATION = 0.5f;
    private const float REMOVAL_ALL_ANIMATION_DURATION = 1f;

    [Header("Party Members")]
    [SerializeField] private List<GameObject> partyMembers = new List<GameObject>();

    [Space(10), Header("Party Size")]
    [SerializeField] private int maxPartySize = 4;
    [SerializeField] private int currentPartySize = 0;

    [Space(10), Header("Party Follow Settings")]
    [SerializeField] private float partyMemberSpacing = 2.0f; // Spacing between party members in the scene
    [SerializeField] private float partyMemberSpeed = 5.0f; // Speed at which party members move in the scene
    [SerializeField] private float followSmoothTime = 0.15f; // Smooth time for party member movement
    [SerializeField] public bool followAsLine = true; // If true, party members will follow in a line; if false, they will follow in a more natural formation

    private GameObject player;
    private Transform playerTransform;
    private Vector3 lastPlayerPosition;
    private Vector3 lastMovementDirection = Vector3.right;
    private List<Vector3> partyMemberVelocities = new List<Vector3>();
    private List<Vector3> originalPartyMemberLocation = new List<Vector3>();
    private List<Quaternion> originalPartyMemberRotation = new List<Quaternion>();

    public void Start()
    {
        if (partyMembers == null)
        {
            partyMembers = new List<GameObject>();
        }

        player = UniversalPlayerReference.Instance.player;
        if (player != null)
        {
            playerTransform = player.transform;
            lastPlayerPosition = playerTransform.position;
        }

        while (partyMemberVelocities.Count < partyMembers.Count)
        {
            partyMemberVelocities.Add(Vector3.zero);
            originalPartyMemberLocation.Add(Vector3.zero);
        }
    }

    private void Update()
    {
        if (player == null || playerTransform == null)
        {
            Debug.LogWarning("Player reference is null. Cannot update party members' positions.");
            return;
        }

        if (partyMembers.Count <= 0)
        {
            return; // No party members to update
        }

        Vector3 playerPosition = playerTransform.position; // Get the player's current position
        Vector3 playerMovement = playerPosition - lastPlayerPosition; // Calculate the player's movement vector

        // Normalize the movement vector to get the direction of movement
        if (playerMovement.sqrMagnitude > 0.0001f)
        {
            lastMovementDirection = playerMovement.normalized;
        }
        lastPlayerPosition = playerPosition;

        UpdatePartyMemberPositions(playerPosition);
        UpdatePartyMemberRotations(playerPosition);
    }

    #region 
    // Used by in game events to change layouts
    public void ChangePartyLayout()
    {
        if (followAsLine)
        {
            followAsLine = false;
            Debug.Log("Party layout changed to natural formation.");
        }
        else
        {
            followAsLine = true;
            Debug.Log("Party layout changed to line formation.");
        }
    }
    #endregion

    #region Party Member Collider and Interaction Management
    private void SetCharacterColliders(GameObject character, bool enabled)
    {
        foreach (Collider col in character.GetComponentsInChildren<Collider>())
        {
            col.enabled = enabled;
        }
    }

    private void SetCharacterInteractable(GameObject character, bool interactable)
    {
        CharacterInteraction characterSO = character.GetComponent<CharacterInteraction>();
        if (characterSO != null)
        {
            characterSO.interactable = interactable;
        }
    }
    #endregion

    #region Party Member Animation Coroutines
    private void RotateAndMovePartyMemberToOriginalLocation(GameObject gameObject, Vector3 targetPosition, 
    Quaternion targetRotation, Quaternion originalRotation, float duration)
    {
        StartCoroutine(RotateAndMovePartyMemberToPosition(gameObject, targetRotation, targetPosition, originalRotation, duration));
    }

    private IEnumerator RotateMemberToOriginalRotation(GameObject partyMember, Quaternion targetRotation, float duration)
    {
        float elapsedTime = 0f;
        Quaternion startingRotation = partyMember.transform.rotation;

        while (elapsedTime < duration)
        {
            partyMember.transform.rotation = Quaternion.Slerp(startingRotation, targetRotation, elapsedTime / duration);
            elapsedTime += Time.deltaTime;
            yield return null;
        }

        partyMember.transform.rotation = targetRotation; // Ensure the final rotation is set
    }

    private IEnumerator MovePartyMemberToPosition(GameObject partyMember, Vector3 targetPosition, float duration)
    {
        float elapsedTime = 0f;
        Vector3 startingPosition = partyMember.transform.position;

        while (elapsedTime < duration)
        {
            partyMember.transform.position = Vector3.Lerp(startingPosition, targetPosition, elapsedTime / duration);
            elapsedTime += Time.deltaTime;
            yield return null;
        }

        partyMember.transform.position = targetPosition; // Ensure the final position is set
        
    }

    private IEnumerator RotateAndMovePartyMemberToPosition(GameObject partyMember, Quaternion targetRotation, Vector3 targetPosition, Quaternion originalRotation, float duration)
    {
        float elapsedTime = 0f;
        Quaternion startingRotation = partyMember.transform.rotation;

        while (elapsedTime < duration)
        {
            partyMember.transform.rotation = Quaternion.Slerp(startingRotation, targetRotation, elapsedTime / duration);
            elapsedTime += Time.deltaTime;
            yield return null;
        }

        partyMember.transform.rotation = targetRotation; // Ensure the final rotation is set

        StartCoroutine(MovePartyMemberToPosition(partyMember, targetPosition, duration));

        yield return new WaitForSeconds(duration); // Wait for the movement to complete before starting the rotation back to original

        StartCoroutine(RotateMemberToOriginalRotation(partyMember, originalRotation, duration));
    }
    #endregion

    #region Add/Remove Party Members
     // Adds member to a party, turns off their collider to avoid player collision, and turns off their dialogue interaction. 
    public void AddCharacterToParty(GameObject character)
    {
        if (currentPartySize >= maxPartySize)
        {
            Debug.LogWarning("Cannot add character to party: Party is full.");
            return;
        }

        SetCharacterColliders(character, false);
        SetCharacterInteractable(character, false);

        partyMembers.Add(character);
        originalPartyMemberLocation.Add(character.transform.position);
        originalPartyMemberRotation.Add(character.transform.rotation);
        partyMemberVelocities.Add(Vector3.zero);
        
        currentPartySize++;
        Debug.Log($"Character {character.name} added to the party.");
    }

    // Reverse of AddCharacterToParty
    // Removes member from party, turns on their collider to allow player collision, and turns on their dialogue interaction.
    public void RemoveCharacterFromParty(GameObject character)
    {
        int index = partyMembers.IndexOf(character);
        if (index == -1)
        {
            Debug.LogWarning($"Character {character.name} is not in the party.");
            return;
        }

        Vector3 originalPosition = originalPartyMemberLocation[index];
        Quaternion originalRotation = originalPartyMemberRotation[index];
        
        // Calculate direction to original position and create rotation facing that direction
        Vector3 directionToOriginal = (originalPosition - character.transform.position).normalized;
        Quaternion rotationTowardOriginal = Quaternion.LookRotation(directionToOriginal);

        RotateAndMovePartyMemberToOriginalLocation(character, originalPosition, rotationTowardOriginal, originalRotation, REMOVAL_ANIMATION_DURATION);

        SetCharacterColliders(character, true);
        SetCharacterInteractable(character, true);

        partyMembers.RemoveAt(index);
        originalPartyMemberLocation.RemoveAt(index);
        partyMemberVelocities.RemoveAt(index);
        originalPartyMemberRotation.RemoveAt(index);
        
        currentPartySize--;
        Debug.Log($"Character {character.name} removed from the party.");
    }

    // Same as RemoveCharacterFromParty but removes all party members at once.
    public void RemoveAllCharactersFromParty()
    {
        for (int i = partyMembers.Count - 1; i >= 0; i--)
        {
            GameObject character = partyMembers[i];
            
            SetCharacterColliders(character, true);
            SetCharacterInteractable(character, true);

            Vector3 originalPosition = originalPartyMemberLocation[i];
            Quaternion originalRotation = originalPartyMemberRotation[i];
            
            // Calculate direction to original position and create rotation facing that direction
            Vector3 directionToOriginal = (originalPosition - character.transform.position).normalized;
            Quaternion rotationTowardOriginal = Quaternion.LookRotation(directionToOriginal);

            RotateAndMovePartyMemberToOriginalLocation(character, originalPosition, rotationTowardOriginal, originalRotation, REMOVAL_ALL_ANIMATION_DURATION);
        }

        originalPartyMemberLocation.Clear();
        originalPartyMemberRotation.Clear();
        partyMembers.Clear();
        partyMemberVelocities.Clear();
        currentPartySize = 0;
        Debug.Log("All characters removed from the party.");
    }

    #endregion

    #region Party Member Positioning and Rotation
    // Depending on the followAsLine boolean, this function will return a position for the party member to move to.
    private Vector3 GetFormationPosition(Vector3 playerPosition, Vector3 behindOffset, int index)
    {
        // Simply positions the party members in a line behind the player, with spacing defined by partyMemberSpacing.
        if (followAsLine)
        {
            return playerPosition + behindOffset * ((index + 1) * partyMemberSpacing);
        }

        // Positions the party members in a more natural formation behind the player, with some lateral offset.
        Vector3 lateralDirection = Vector3.Cross(behindOffset, Vector3.up).normalized;
        float groupSpread = partyMemberSpacing * 0.8f;
        float lateralOffset = (index - (partyMembers.Count - 1) * 0.5f) * groupSpread;

        return playerPosition + behindOffset * (partyMemberSpacing * 0.75f) + lateralDirection * lateralOffset;
    }

    // Updates the positions of the party members based on the player's position and movement direction.
    private void UpdatePartyMemberPositions(Vector3 playerPosition)
    {
        Vector3 behindOffset = -lastMovementDirection;

        // Ensure that the behindOffset is not zero to avoid issues with movement calculations.
        if (behindOffset == Vector3.zero)
        {
            behindOffset = Vector3.back;
        }

        for (int i = 0; i < partyMembers.Count; i++)
        {
            GameObject partyMemberObject = partyMembers[i]; // Get the current party member object
            if (partyMemberObject == null)
                continue;

            // Calculate the target position for the party member based on the player's position and the desired formation.
            Vector3 targetPosition = GetFormationPosition(playerPosition, behindOffset, i);

            // Ensure that the partyMemberVelocities list has enough entries to match the number of party members.
            if (partyMemberVelocities.Count <= i)
            {
                partyMemberVelocities.Add(Vector3.zero);
            }

            // Smoothly move the party member towards the target position using SmoothDamp for a natural following effect.
            Vector3 currentVelocity = partyMemberVelocities[i];
            Transform memberTransform = partyMemberObject.transform;
            memberTransform.position = Vector3.SmoothDamp(
                memberTransform.position,
                targetPosition,
                ref currentVelocity,
                followSmoothTime,
                partyMemberSpeed,
                Time.deltaTime);
            partyMemberVelocities[i] = currentVelocity;
        }
    }

    // Updates the rotations of the party members to face the player.
    private void UpdatePartyMemberRotations(Vector3 playerPosition)
    {
        for (int i = 0; i < partyMembers.Count; i++)
        {
            GameObject partyMemberObject = partyMembers[i];
            if (partyMemberObject == null)
                continue;

            Transform memberTransform = partyMemberObject.transform;
            Vector3 directionToPlayer = (playerPosition - memberTransform.position).normalized;
            Quaternion targetRotation = Quaternion.LookRotation(directionToPlayer);
            memberTransform.rotation = Quaternion.Slerp(memberTransform.rotation, targetRotation, Time.deltaTime * partyMemberSpeed);
        }
    }

    #endregion
}
