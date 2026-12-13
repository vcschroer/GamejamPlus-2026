using UnityEngine;
using UnityEngine.EventSystems;

public class CardPointerTarget : MonoBehaviour, IPointerEnterHandler, IPointerClickHandler
{
    private CardDraftUIController controller;
    private int playerNumber;
    private int slotIndex;

    public void Init(CardDraftUIController draftController, int ownerPlayerNumber, int index)
    {
        controller = draftController;
        playerNumber = ownerPlayerNumber;
        slotIndex = index;
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        if (controller != null)
        {
            controller.OnCardHoveredByMouse(playerNumber, slotIndex);
        }
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (eventData.button == PointerEventData.InputButton.Left && controller != null)
        {
            controller.OnCardClickedByMouse(playerNumber, slotIndex);
        }
    }
}