/// <summary>
/// Takes a delivered item somewhere else instead of resolving it on this patient copy, e.g. to the
/// game instance that simulates the patient in co-op (see BasePatient.IsMirror). The carrier's item has
/// already been taken; the relay reports the outcome later.
/// </summary>
public interface IDeliveryRelay
{
    void Relay(BasePatient patient, ItemData item);
}
