using System;

public static class TutorialEvents
{
    public static event Action RequestInspected;
    public static event Action<ItemData> ItemPickedUp;
    public static event Action RequestFulfilled;
    public static event Action FoodConsumed;
    public static event Action DrinkConsumed;

    public static void RaiseRequestInspected()
    {
        RequestInspected?.Invoke();
    }

    public static void RaiseItemPickedUp(ItemData item)
    {
        ItemPickedUp?.Invoke(item);
    }

    public static void RaiseRequestFulfilled()
    {
        RequestFulfilled?.Invoke();
    }

    public static void RaiseFoodConsumed()
    {
        FoodConsumed?.Invoke();
    }

    public static void RaiseDrinkConsumed()
    {
        DrinkConsumed?.Invoke();
    }
}