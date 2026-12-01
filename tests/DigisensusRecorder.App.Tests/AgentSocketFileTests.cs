using System.Text;
using DigisensusRecorder.Core;

namespace DigisensusRecorder.App.Tests;

public class AgentSocketFileTests
{
    [Fact]
    public void TheAgentSocketWorksAtAPathAndSurvivesAStaleFile()
    {
        using var folder = new TemporaryFolder();
        var name = Path.Combine(folder.File("run"), "agent.sock");
        Directory.CreateDirectory(folder.File("run"));
        File.WriteAllText(name, "left by a copy that crashed");

        AgentSocketFile.Prepare(name);
        var server = new AgentSocketServer(name, request => Task.FromResult(Encoding.UTF8.GetBytes("{\"ok\":true,\"result\":{\"heard\":true}}")));
        server.Start();
        try
        {
            var reply = new AgentSocketClient(name).Send("get_status", new Dictionary<string, object?>(), "test");

            Assert.True(reply.GetProperty("heard").GetBoolean());
        }
        finally
        {
            server.Stop();
        }
    }

    [Fact]
    public void APipeNameNeedsNoFolder()
    {
        AgentSocketFile.Prepare("DigisensusRecorder.agent.0123456789abcdef");
    }
}
