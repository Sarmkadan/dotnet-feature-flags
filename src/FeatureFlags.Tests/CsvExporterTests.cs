using System;
using System.Collections.Generic;
using FeatureFlags.Formatters;
using FeatureFlags.Models;
using Xunit;

namespace FeatureFlags.Tests;

public class CsvExporterTests
{
    [Fact]
    public void ExportFeatureFlags_WithEmptyCollection_ReturnsHeaderOnly()
    {
        // Act
        var csv = CsvExporter.ExportFeatureFlags(new List<FeatureFlag>());

        // Assert
        Assert.Equal("Id,Key,DisplayName,Description,IsEnabled,RolloutType,PercentageRollout,CreatedAt,UpdatedAt,CreatedBy" + Environment.NewLine, csv);
    }

    [Fact]
    public void ExportFeatureFlags_WithSpecialCharacters_EscapesCorrectly()
    {
        // Arrange
        var flags = new List<FeatureFlag>
        {
            new FeatureFlag
            {
                Id = 1,
                Key = "test,flag",
                DisplayName = "Display\"Name",
                Description = "Line\nBreak",
                IsEnabled = true,
                CreatedBy = "user"
            }
        };

        // Act
        var csv = CsvExporter.ExportFeatureFlags(flags);

        // Assert
        Assert.Contains("\"test,flag\"", csv);
        Assert.Contains("\"Display\"\"Name\"", csv);
        Assert.Contains("\"Line\nBreak\"", csv);
    }

    [Fact]
    public void ExportFeatureFlags_WithCarriageReturn_EscapesCorrectly()
    {
        // Arrange
        var flags = new List<FeatureFlag>
        {
            new FeatureFlag
            {
                Id = 1,
                Key = "test",
                DisplayName = "Display",
                Description = "Line\rBreak",
                IsEnabled = true,
                CreatedBy = "user"
            }
        };

        // Act
        var csv = CsvExporter.ExportFeatureFlags(flags);

        // Assert - CR should be quoted
        Assert.Contains("\"Line\rBreak\"", csv);
    }

    [Fact]
    public void ExportFeatureFlags_WithFormulaInjectionPrefix_NeutralizesWithSingleQuote()
    {
        // Arrange
        var flags = new List<FeatureFlag>
        {
            new FeatureFlag
            {
                Id = 1,
                Key = "test",
                DisplayName = "=SUM(A1:A10)",
                Description = "Normal description",
                IsEnabled = true,
                CreatedBy = "user"
            }
        };

        // Act
        var csv = CsvExporter.ExportFeatureFlags(flags);

        // Assert - formula prefix should be neutralized with leading single quote inside quotes
        Assert.Contains("\"'=SUM(A1:A10)\"", csv);
    }

    [Fact]
    public void ExportFeatureFlags_WithPlusPrefix_NeutralizesWithSingleQuote()
    {
        // Arrange
        var flags = new List<FeatureFlag>
        {
            new FeatureFlag
            {
                Id = 1,
                Key = "test",
                DisplayName = "+CMD",
                Description = "Normal",
                IsEnabled = true,
                CreatedBy = "user"
            }
        };

        // Act
        var csv = CsvExporter.ExportFeatureFlags(flags);

        // Assert
        Assert.Contains("\"'+CMD\"", csv);
    }

    [Fact]
    public void ExportFeatureFlags_WithMinusPrefix_NeutralizesWithSingleQuote()
    {
        // Arrange
        var flags = new List<FeatureFlag>
        {
            new FeatureFlag
            {
                Id = 1,
                Key = "test",
                DisplayName = "-CMD",
                Description = "Normal",
                IsEnabled = true,
                CreatedBy = "user"
            }
        };

        // Act
        var csv = CsvExporter.ExportFeatureFlags(flags);

        // Assert
        Assert.Contains("\"'-CMD\"", csv);
    }

    [Fact]
    public void ExportFeatureFlags_WithAtPrefix_NeutralizesWithSingleQuote()
    {
        // Arrange
        var flags = new List<FeatureFlag>
        {
            new FeatureFlag
            {
                Id = 1,
                Key = "test",
                DisplayName = "@SUM",
                Description = "Normal",
                IsEnabled = true,
                CreatedBy = "user"
            }
        };

        // Act
        var csv = CsvExporter.ExportFeatureFlags(flags);

        // Assert
        Assert.Contains("\"'@SUM\"", csv);
    }

    [Fact]
    public void ExportFeatureFlags_WithTabPrefix_NeutralizesWithSingleQuote()
    {
        // Arrange
        var flags = new List<FeatureFlag>
        {
            new FeatureFlag
            {
                Id = 1,
                Key = "test",
                DisplayName = "\tTabStart",
                Description = "Normal",
                IsEnabled = true,
                CreatedBy = "user"
            }
        };

        // Act
        var csv = CsvExporter.ExportFeatureFlags(flags);

        // Assert
        Assert.Contains("\"'\tTabStart\"", csv);
    }

    [Fact]
    public void ExportAuditLogs_WithEmptyCollection_ReturnsHeaderOnly()
    {
        // Act
        var csv = CsvExporter.ExportAuditLogs(new List<AuditLog>());

        // Assert
        Assert.Equal("Id,FeatureFlagId,Action,ChangedBy,Timestamp,OldValue,NewValue" + Environment.NewLine, csv);
    }

    [Fact]
    public void ExportAuditLogs_WithSpecialCharacters_EscapesCorrectly()
    {
        // Arrange
        var logs = new List<AuditLog>
        {
            new AuditLog
            {
                Id = 1,
                FeatureFlagId = 1,
                Action = FeatureFlags.Enums.AuditAction.Created,
                ChangedBy = "user,name",
                OldValue = "old\"value",
                NewValue = "new\nvalue"
            }
        };

        // Act
        var csv = CsvExporter.ExportAuditLogs(logs);

        // Assert
        Assert.Contains("\"user,name\"", csv);
        Assert.Contains("\"old\"\"value\"", csv);
        Assert.Contains("\"new\nvalue\"", csv);
    }

    [Fact]
    public void ExportAuditLogs_WithFormulaInjectionInOldValue_Neutralizes()
    {
        // Arrange
        var logs = new List<AuditLog>
        {
            new AuditLog
            {
                Id = 1,
                FeatureFlagId = 1,
                Action = FeatureFlags.Enums.AuditAction.Updated,
                ChangedBy = "user",
                OldValue = "=DANGEROUS()",
                NewValue = "safe"
            }
        };

        // Act
        var csv = CsvExporter.ExportAuditLogs(logs);

        // Assert
        Assert.Contains("\"'=DANGEROUS()\"", csv);
    }

    [Fact]
    public void ParseFeatureFlags_WithInvalidCsv_ReturnsEmptyList()
    {
        // Act
        var flags = CsvParser.ParseFeatureFlags("invalid-csv");

        // Assert
        Assert.Empty(flags);
    }

    [Fact]
    public void ParseFeatureFlags_WithNullInput_ThrowsArgumentNullException()
    {
        // Act & Assert
        Assert.Throws<ArgumentNullException>(() => CsvParser.ParseFeatureFlags(null!));
    }

    [Fact]
    public void ParseFeatureFlags_CrlfInQuotedField_RoundTrips()
    {
        // Arrange - create a flag with CRLF in description
        var flags = new List<FeatureFlag>
        {
            new FeatureFlag
            {
                Id = 1,
                Key = "test-flag",
                DisplayName = "Test Flag",
                Description = "Line 1\r\nLine 2",
                IsEnabled = true,
                CreatedBy = "user"
            }
        };

        // Act - export then parse
        var csv = CsvExporter.ExportFeatureFlags(flags);
        var parsed = CsvParser.ParseFeatureFlags(csv);

        // Assert
        Assert.Single(parsed);
        Assert.Equal("test-flag", parsed[0].Key);
        Assert.Equal("Test Flag", parsed[0].DisplayName);
        Assert.Equal("Line 1\r\nLine 2", parsed[0].Description);
        Assert.True(parsed[0].IsEnabled);
    }

    [Fact]
    public void ParseFeatureFlags_LfInQuotedField_RoundTrips()
    {
        // Arrange - create a flag with LF in description
        var flags = new List<FeatureFlag>
        {
            new FeatureFlag
            {
                Id = 1,
                Key = "test-flag",
                DisplayName = "Test Flag",
                Description = "Line 1\nLine 2",
                IsEnabled = true,
                CreatedBy = "user"
            }
        };

        // Act - export then parse
        var csv = CsvExporter.ExportFeatureFlags(flags);
        var parsed = CsvParser.ParseFeatureFlags(csv);

        // Assert
        Assert.Single(parsed);
        Assert.Equal("Line 1\nLine 2", parsed[0].Description);
    }

    [Fact]
    public void ParseFeatureFlags_EmbeddedQuotes_RoundTrips()
    {
        // Arrange - create a flag with embedded quotes in display name
        var flags = new List<FeatureFlag>
        {
            new FeatureFlag
            {
                Id = 1,
                Key = "test-flag",
                DisplayName = "He said \"Hello\"",
                Description = "Normal",
                IsEnabled = true,
                CreatedBy = "user"
            }
        };

        // Act - export then parse
        var csv = CsvExporter.ExportFeatureFlags(flags);
        var parsed = CsvParser.ParseFeatureFlags(csv);

        // Assert
        Assert.Single(parsed);
        Assert.Equal("He said \"Hello\"", parsed[0].DisplayName);
    }

    [Fact]
    public void ParseFeatureFlags_FormulaInjectionInDisplayName_RoundTrips()
    {
        // Arrange - create a flag with formula injection prefix
        var flags = new List<FeatureFlag>
        {
            new FeatureFlag
            {
                Id = 1,
                Key = "test-flag",
                DisplayName = "=SUM(A1:A10)",
                Description = "Normal",
                IsEnabled = true,
                CreatedBy = "user"
            }
        };

        // Act - export then parse
        var csv = CsvExporter.ExportFeatureFlags(flags);
        var parsed = CsvParser.ParseFeatureFlags(csv);

        // Assert - the single quote prefix is preserved as part of the value (neutralizes formula injection in Excel)
        Assert.Single(parsed);
        Assert.Equal("'=SUM(A1:A10)", parsed[0].DisplayName);
    }
}
