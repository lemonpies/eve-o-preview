namespace EveOPreview.Services.Implementation
{
	static class EveProcess
	{
		// EVE's process name, as the system process list gives it (the default ExecutablesToPreview names it too). A build
		// for the test suite replaces both with the test client's, so it treats the test clients as EVE clients here too
		internal const string Name = "exefile";
	}
}
