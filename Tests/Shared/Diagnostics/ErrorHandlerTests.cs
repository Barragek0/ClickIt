namespace ClickIt.Tests.Shared.Diagnostics
{
    [TestClass]
    public class ErrorHandlerTests
    {
        [TestMethod]
        [TestCategory("Regression")]
        public void UnobservedTaskException_LogsInnerExceptionAndStackTrace()
        {
            var settings = new ClickItSettings();
            settings.DebugMode.Value = true;
            var logged = new List<string>();
            var handler = new ErrorHandler(settings, (message, _) => logged.Add(message), static (_, _) => { });
            Exception exception;
            try
            {
                throw new IndexOutOfRangeException("sample failure");
            }
            catch (IndexOutOfRangeException caught)
            {
                exception = caught;
            }
            var args = new UnobservedTaskExceptionEventArgs(new AggregateException(exception));
            var callback = (EventHandler<UnobservedTaskExceptionEventArgs>)typeof(ErrorHandler)
                .GetMethod("HandleUnobservedTaskException", BindingFlags.Instance | BindingFlags.NonPublic)!
                .CreateDelegate(typeof(EventHandler<UnobservedTaskExceptionEventArgs>), handler);

            callback(null, args);

            logged.Should().ContainSingle();
            logged[0].Should().Contain("System.IndexOutOfRangeException: sample failure");
            logged[0].Should().Contain(nameof(UnobservedTaskException_LogsInnerExceptionAndStackTrace));
            handler.RecentErrors.Should().ContainSingle().Which.Should().Contain("sample failure");
            args.Observed.Should().BeTrue();
        }

        [TestMethod]
        public void LogError_WhenDebugModeDisabled_DoesNotLogButTracksRecentErrors()
        {
            var settings = new ClickItSettings();
            var loggedErrors = new List<string>();
            var handler = new ErrorHandler(
                settings,
                (message, _) => loggedErrors.Add(message),
                static (_, _) => { });

            settings.DebugMode.Value = false;

            handler.LogError("background failure", frame: 7);

            loggedErrors.Should().BeEmpty();
            handler.RecentErrors.Should().ContainSingle();
            handler.RecentErrors[0].Should().Contain("background failure");
        }

        [TestMethod]
        public void LogError_WhenDebugModeEnabled_LogsAndTracksRecentErrors()
        {
            var settings = new ClickItSettings();
            var loggedErrors = new List<(string Message, int Frame)>();
            var handler = new ErrorHandler(
                settings,
                (message, frame) => loggedErrors.Add((message, frame)),
                static (_, _) => { });

            settings.DebugMode.Value = true;

            handler.LogError("visible failure", frame: 9);

            loggedErrors.Should().ContainSingle();
            loggedErrors[0].Message.Should().Be("visible failure");
            loggedErrors[0].Frame.Should().Be(9);
            handler.RecentErrors.Should().ContainSingle();
            handler.RecentErrors[0].Should().Contain("visible failure");
        }

        [DataTestMethod]
        [DataRow(false, true, false, true, false)]
        [DataRow(true, false, false, true, false)]
        [DataRow(true, true, true, false, false)]
        [DataRow(true, true, true, true, true)]
        [DataRow(true, true, false, false, true)]
        public void LogMessage_PreservesDebugGatesAndExactArgumentValues(
            bool debug, bool messages, bool requireLocal, bool localDebug, bool expected)
        {
            var settings = new ClickItSettings();
            settings.DebugMode.Value = debug;
            settings.LogMessages.Value = messages;
            List<(string Message, int Frame)> observed = [];
            var handler = new ErrorHandler(settings, static (_, _) => { },
                (message, frame) => observed.Add((message, frame)));

            handler.LogMessage(requireLocal, localDebug, "ordinary diagnostic", 11);

            if (expected)
                observed.Should().Equal(("ordinary diagnostic", 11));
            else
                observed.Should().BeEmpty();
        }
    }
}
