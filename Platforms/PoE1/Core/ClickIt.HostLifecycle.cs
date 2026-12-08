namespace ClickIt
{
    public partial class ClickIt
    {
        private void OnHostLoad() => CanUseMultiThreading = true;

        private static void OnHostShutdown() { }
    }
}
