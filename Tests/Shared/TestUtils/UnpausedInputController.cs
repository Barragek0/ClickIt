namespace ClickIt.Tests.Shared.TestUtils
{
    // These scenarios exercise gates after pause validation without creating a host graph.
    public static class UnpausedInputController
    {
        internal static GameController? Create(GameController? windowSource = null)
        {
#if CLICKIT_POE2
            var controller = (ControllerProbe)RuntimeHelpers.GetUninitializedObject(typeof(ControllerProbe));
            controller.IngameState = new StateProbe();
            controller.Game = new GameProbe();
            if (windowSource != null)
                RuntimeMemberAccessor.SetRequiredMember(controller, nameof(GameController.Window), windowSource.Window);
            return controller;
#else
            return windowSource;
#endif
        }

#if CLICKIT_POE2
        public sealed class ControllerProbe : GameController
        {
            public ControllerProbe() : base(null!, null!, null!) { }
            public new object? IngameState { get; set; }
            public new object? Game { get; set; }
        }

        public sealed class GameProbe
        {
            public bool IsEscapeState => false;
        }

        public sealed class StateProbe
        {
            public Element? UIHoverElement => null;
        }
#endif
    }
}
