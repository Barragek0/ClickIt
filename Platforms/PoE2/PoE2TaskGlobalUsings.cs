// Existing shared iterators use the host's integer-millisecond wait spelling.
// This alias is selected only for PoE2 builds that include the replacement scheduler.
global using WaitTime = ClickIt.Platforms.PoE2.PoE2WaitTime;
