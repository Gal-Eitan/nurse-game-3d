using System.Runtime.CompilerServices;

// Lets tests drive time-based logic (e.g. BasePatient.Tick) deterministically.
[assembly: InternalsVisibleTo("LastShift.Tests.EditMode")]
[assembly: InternalsVisibleTo("LastShift.Tests.PlayMode")]
