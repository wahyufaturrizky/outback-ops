using Npgsql;
using Outback.Api.Common;
using Outback.Api.Data;
using Outback.Api.Features.Wells;

namespace Outback.Api.Tests;

public class UnitTests
{
    [Fact]
    public void Neon_url_becomes_a_connection_string_with_ssl()
    {
        var cs = new NpgsqlConnectionStringBuilder(Database.FromUrl("postgresql://app:p%40ss@ep-cool-1.ap-southeast-2.aws.neon.tech/outback?sslmode=require"));
        Assert.Equal("ep-cool-1.ap-southeast-2.aws.neon.tech", cs.Host);
        Assert.Equal("p@ss", cs.Password);
        Assert.Equal("outback", cs.Database);
        Assert.Equal(SslMode.Require, cs.SslMode);
    }

    [Fact]
    public void Key_value_connection_string_is_left_alone()
    {
        const string cs = "Host=localhost;Database=x";
        Assert.Equal(cs, Database.FromUrl(cs));
    }

    [Theory]
    [InlineData(PumpCondition.Normal, 90)]
    [InlineData(PumpCondition.FluidPound, 0)]
    public void Fluid_pound_card_drops_load_part_way_down_the_stroke(PumpCondition condition, double minFillage)
    {
        var well = new Well { Code = "T-01", Name = "Test", Condition = condition, DepthM = 1800, StrokeLengthM = 3, StrokesPerMin = 6 };
        var card = DynaCard.For(well);
        Assert.True(card.Diagnosis.FillagePercent >= minFillage);

        // Halfway down the downstroke a full pump carries no fluid load; a pounding pump still does.
        var mid = card.Pump.Skip(card.Pump.Length / 2).OrderBy(p => Math.Abs(p.Position - 1.5)).First();
        if (condition == PumpCondition.Normal) Assert.True(mid.Load < 1);
        else Assert.True(mid.Load > 10);
    }

    [Fact]
    public void Every_role_can_view_and_only_admins_manage_users()
    {
        foreach (var role in Enum.GetValues<Role>())
        {
            Assert.True(Permission.Has(role, Permission.ViewOperations));
            Assert.Equal(role == Role.Admin, Permission.Has(role, Permission.ManageUsers));
        }
    }
}
