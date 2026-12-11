#nullable enable

using System;
using FeatureFlags.CLI;
using Xunit;

namespace FeatureFlags.Tests;

public class CliArgumentParserTests
{
    private readonly CliArgumentParser _parser = new();

    [Fact]
    public void Parse_WithNullArgs_ThrowsArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>(() => CliArgumentParser.Parse(null!));
    }

    [Fact]
    public void Parse_WithEmptyArgs_ReturnsHelpCommandWithoutArguments()
    {
        // Act
        CliCommand command = CliArgumentParser.Parse(Array.Empty<string>());

        // Assert
        Assert.Equal("help", command.Command);
        Assert.Empty(command.Arguments);
    }

    [Theory]
    [InlineData("help")]
    [InlineData("-h")]
    [InlineData("--help")]
    [InlineData("--HELP")]
    public void Parse_WithHelpToken_SetsShowHelp(string token)
    {
        // Act
        CliCommand command = CliArgumentParser.Parse(new[] { token });

        // Assert
        Assert.Equal("help", command.Command);
        Assert.True(command.ShowHelp);
    }

    [Theory]
    [InlineData("evaluate")]
    [InlineData("create")]
    [InlineData("update")]
    [InlineData("list")]
    [InlineData("get")]
    [InlineData("enable")]
    [InlineData("disable")]
    [InlineData("audit")]
    [InlineData("export")]
    [InlineData("import")]
    [InlineData("webhook")]
    public void Parse_WithSupportedCommand_SetsCommandName(string name)
    {
        // Act
        CliCommand command = CliArgumentParser.Parse(new[] { name });

        // Assert
        Assert.Equal(name, command.Command);
        Assert.False(command.ShowHelp);
    }

    [Fact]
    public void Parse_CommandName_IsMatchedCaseInsensitivelyAndLowercased()
    {
        // Act
        CliCommand command = CliArgumentParser.Parse(new[] { "EVALUATE", "--key", "k" });

        // Assert
        Assert.Equal("evaluate", command.Command);
        Assert.Equal("k", command.GetArgument("key"));
    }

    [Fact]
    public void Parse_CreateWithOptionPairs_StoresValuesUnderDocumentedKeys()
    {
        // Act
        CliCommand command = CliArgumentParser.Parse(new[]
        {
            "create", "--key", "new-checkout", "--name", "New Checkout",
            "--description", "Redesigned flow", "--rollout-type", "gradual", "--percentage", "25"
        });

        // Assert
        Assert.Equal("create", command.Command);
        Assert.Equal("new-checkout", command.GetArgument("key"));
        Assert.Equal("New Checkout", command.GetArgument("name"));
        Assert.Equal("Redesigned flow", command.GetArgument("description"));
        Assert.Equal("gradual", command.GetArgument("rolloutType"));
        Assert.Equal("25", command.GetArgument("percentage"));
        Assert.False(command.HasArgument("rollout-type"));
    }

    [Fact]
    public void Parse_OptionValues_AreKeptExactlyAsTyped()
    {
        // Act
        CliCommand command = CliArgumentParser.Parse(new[] { "evaluate", "--user", "John@Example.com" });

        // Assert
        Assert.Equal("John@Example.com", command.GetArgument("user"));
    }

    [Fact]
    public void Parse_EqualsSyntax_IsNotSupported_AndIsIgnored()
    {
        // The README documents only "--name value" pairs. "--key=value" is a single token
        // that matches no option, so it is dropped.
        CliCommand command = CliArgumentParser.Parse(new[] { "enable", "--key=payment-v2" });

        Assert.Equal("enable", command.Command);
        Assert.False(command.HasArgument("key"));
        Assert.Empty(command.Arguments);
    }

    [Fact]
    public void Parse_OptionWithNoValueAtEnd_IsIgnored()
    {
        CliCommand enable = CliArgumentParser.Parse(new[] { "enable", "--key" });
        CliCommand list = CliArgumentParser.Parse(new[] { "list", "--page" });

        Assert.False(enable.HasArgument("key"));
        Assert.False(list.HasArgument("page"));
        Assert.Empty(enable.Arguments);
        Assert.Empty(list.Arguments);
    }

    [Fact]
    public void Parse_OptionValueStartingWithDash_IsConsumedAsValue()
    {
        // The README does not define this case. The parser takes the next token as the value
        // whatever it looks like, so "--user" becomes the value of "--key" and "john" is then unmatched.
        CliCommand command = CliArgumentParser.Parse(new[] { "evaluate", "--key", "--user", "john" });

        Assert.Equal("--user", command.GetArgument("key"));
        Assert.False(command.HasArgument("user"));
    }

    [Fact]
    public void Parse_RepeatedOption_LaterValueWins()
    {
        CliCommand command = CliArgumentParser.Parse(new[] { "get", "--key", "first", "--key", "second" });

        Assert.Equal("second", command.GetArgument("key"));
        Assert.Single(command.Arguments);
    }

    [Fact]
    public void Parse_UnknownOption_IsIgnored()
    {
        CliCommand command = CliArgumentParser.Parse(new[] { "enable", "--keyy", "payment-v2", "--key", "real" });

        Assert.Equal("real", command.GetArgument("key"));
        Assert.Single(command.Arguments);
    }

    [Fact]
    public void Parse_HelpAfterEvaluateOrCreate_SetsShowHelp()
    {
        CliCommand evaluate = CliArgumentParser.Parse(new[] { "evaluate", "--help" });
        CliCommand create = CliArgumentParser.Parse(new[] { "create", "--help" });

        Assert.True(evaluate.ShowHelp);
        Assert.True(create.ShowHelp);
    }

    [Fact]
    public void Parse_HelpAfterOtherCommands_IsIgnored()
    {
        CliCommand list = CliArgumentParser.Parse(new[] { "list", "--help" });
        CliCommand enable = CliArgumentParser.Parse(new[] { "enable", "--help" });

        Assert.False(list.ShowHelp);
        Assert.False(enable.ShowHelp);
    }

    [Fact]
    public void Parse_WebhookAction_IsLowercasedSecondToken_AndOptionsAreRead()
    {
        CliCommand command = CliArgumentParser.Parse(new[]
        {
            "webhook", "ADD", "--url", "https://example.com/hook", "--event", "flag-updated"
        });

        Assert.Equal("webhook", command.Command);
        Assert.Equal("add", command.GetArgument("action"));
        Assert.Equal("https://example.com/hook", command.GetArgument("url"));
        Assert.Equal("flag-updated", command.GetArgument("event"));
    }

    [Fact]
    public void Parse_UnknownCommand_ThrowsArgumentExceptionWithLowercasedName()
    {
        ArgumentException ex = Assert.Throws<ArgumentException>(() => CliArgumentParser.Parse(new[] { "Frobnicate" }));

        Assert.Equal("Unknown command: frobnicate", ex.Message);
    }

    [Fact]
    public void GetArgument_AndHasArgument_AreCaseSensitiveForKeys()
    {
        CliCommand command = CliArgumentParser.Parse(new[] { "create", "--KEY", "new-checkout" });

        // Option name is matched case-insensitively while parsing and stored in lowercase.
        Assert.Equal("new-checkout", command.GetArgument("key"));
        Assert.True(command.HasArgument("key"));

        Assert.Null(command.GetArgument("KEY"));
        Assert.False(command.HasArgument("KEY"));
    }

    [Fact]
    public void ParseWithValidation_MissingRequiredArgument_ThrowsArgumentException()
    {
        ArgumentException ex = Assert.Throws<ArgumentException>(() =>
            _parser.ParseWithValidation(new[] { "create", "--name", "Test" }, "key"));

        Assert.Equal("Missing required arguments: key", ex.Message);
    }

    [Fact]
    public void ParseWithValidation_WithHelpFlag_ReturnsShowHelpInsteadOfThrowing()
    {
        CliCommand command = _parser.ParseWithValidation(new[] { "create", "--help" }, "key");

        Assert.True(command.ShowHelp);
    }
}
