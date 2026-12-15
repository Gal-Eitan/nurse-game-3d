/// <summary>
/// The tutorial's steps, in order. Every step ends only when the player does what it asks
/// (there is no Continue button to skip one).
/// </summary>
public enum TutorialStage
{
    Movement,     // walk with WASD and look around with the mouse
    Sprint,       // hold Shift while walking
    CheckPatient, // walk to the patient and press E to see the symptom
    GrabItem,     // take an item that treats it from the supply closet
    DeliverItem,  // bring it to the patient and press E
    Hunger,       // eat at the food machine
    Wakefulness,  // drink at the coffee machine
    Completed     // the shift clock starts
}
