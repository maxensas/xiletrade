using System.Text;
using Xiletrade.Library.Models.Application.Configuration.DTO;
using Xiletrade.Library.Models.Application.Serialization;

namespace Xiletrade.Test.CI.Service;

public class WelcomeStartupTests
{
    [Theory]
    [InlineData("""{"options":{"gameversion":0,"language":0,"disable_startup_message":false}}""", false)]
    [InlineData("""{"options":{"gameversion":1,"language":6,"disable_startup_message":false}}""", false)]
    [InlineData("""{"options":{"welcome_setup_pending":true}}""", true)]
    [InlineData("""{"options":{"welcome_setup_pending":true,"disable_startup_message":true}}""", false)]
    public void Welcome_Depends_On_Whether_Setup_Is_Pending(string json, bool showWelcome)
    {
        var serializer = new JsonHelper();
        var config = serializer.Deserialize<ConfigData>(Encoding.UTF8.GetBytes(json));
        var savedConfig = serializer.Deserialize<ConfigData>(serializer.SerializeToUtf8<ConfigData>(config));

        Assert.Equal(showWelcome, config.Options.ShowWelcomeAtStartup);
        Assert.Equal(showWelcome, savedConfig.Options.ShowWelcomeAtStartup);
    }
}
