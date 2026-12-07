using System;
using System.Linq;
using Gulla.Optimizely.DdsExplorer.Services;

namespace Gulla.Optimizely.DdsExplorer.Tests
{
    public class RawModeTests
    {
        [Fact]
        public void View_name_is_bracket_quoted_with_closing_brackets_doubled()
        {
            Assert.Equal("[dbo].[VW_EPiServer.Find.Framework.BestBets.BestBet]", RawStoreReader.ViewName("EPiServer.Find.Framework.BestBets.BestBet"));
            Assert.Equal("[dbo].[VW_a]]; drop table x;--]", RawStoreReader.ViewName("a]; drop table x;--"));
        }

        [Fact]
        public void Type_names_lose_version_culture_and_key_but_keep_the_assembly()
        {
            var stored = "System.Collections.Generic.List`1[[EPiServer.Find.Framework.BestBets.IBestBetCriterion, EPiServer.Find.Framework, Version=16.3.0.0, Culture=neutral, PublicKeyToken=8fe83dea738b45b7]], System.Private.CoreLib, Version=10.0.0.0, Culture=neutral, PublicKeyToken=7cec85d7bea7798e";

            Assert.Equal(
                "System.Collections.Generic.List`1[[EPiServer.Find.Framework.BestBets.IBestBetCriterion, EPiServer.Find.Framework]], System.Private.CoreLib",
                DdsStoreService.ShortTypeName(stored));
        }

        [Fact]
        public void Plain_type_names_are_unchanged()
        {
            Assert.Equal("System.String", DdsStoreService.ShortTypeName("System.String"));
            Assert.Null(DdsStoreService.ShortTypeName(null));
        }

        [Theory]
        [InlineData("String01", typeof(string))]
        [InlineData("Indexed_String03", typeof(string))]
        [InlineData("Integer12", typeof(int))]
        [InlineData("Indexed_Long01", typeof(long))]
        [InlineData("Float02", typeof(double))]
        [InlineData("DateTime01", typeof(DateTime))]
        [InlineData("Binary01", typeof(byte[]))]
        public void Column_names_give_the_type_the_column_holds(string column, Type expected)
        {
            Assert.Equal(expected, RawStoreReader.StorageType(column));
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("String")]
        [InlineData("Name")]
        [InlineData("String01] = 1; drop table x;--")]
        [InlineData("string01")]
        public void Anything_but_a_DDS_column_name_has_no_storage_type(string column)
        {
            Assert.Null(RawStoreReader.StorageType(column));
        }

        [Fact]
        public void Table_name_defaults_to_tblBigTable_and_is_bracket_quoted()
        {
            Assert.Equal("[dbo].[tblBigTable]", RawStoreReader.TableName(null));
            Assert.Equal("[dbo].[tblMyTable]", RawStoreReader.TableName("tblMyTable"));
            Assert.Equal("[dbo].[a]];--]", RawStoreReader.TableName("a];--"));
        }

        [Fact]
        public void Raw_inline_properties_with_a_resolvable_type_and_a_known_column_are_editable()
        {
            var properties = DdsStoreService.DescribeRaw(
            [
                new RawProperty("Created", "Inline", "System.DateTime, mscorlib", "DateTime01", 1),
                new RawProperty("Count", "Inline", "System.Nullable`1[[System.Int32, mscorlib]], mscorlib", "Integer01", 1),
                new RawProperty("Gone", "Inline", "Missing.Type, Missing.Assembly", "String01", 1),
                new RawProperty("Errors", "Collection", "System.Collections.Generic.List`1[[Missing.Item, Missing.Assembly]], mscorlib"),
                new RawProperty("Blob", "Inline", "System.Byte[], mscorlib", "Binary01", 1),
                new RawProperty("NoColumn", "Inline", "System.String, mscorlib"),
                new RawProperty("Ref", "Inline", "EPiServer.Data.Identity, EPiServer.Data", "String02", 1)
            ]).ToDictionary(p => p.Name);

            Assert.False(properties["ItemType"].Editable);
            Assert.True(properties["Created"].Editable);
            Assert.True(properties["Count"].Editable);
            Assert.False(properties["Gone"].Editable);
            Assert.False(properties["Errors"].Editable);
            Assert.False(properties["Blob"].Editable);
            Assert.False(properties["NoColumn"].Editable);
            Assert.False(properties["Ref"].Editable);
        }

        [Fact]
        public void Values_are_converted_to_what_their_column_holds()
        {
            Assert.True(DdsStoreService.TryToStorage((byte)7, typeof(int), out var fromByte));
            Assert.Equal(7, fromByte);
            Assert.True(DdsStoreService.TryToStorage(DayOfWeek.Friday, typeof(int), out var fromEnum));
            Assert.Equal(5, fromEnum);
            Assert.True(DdsStoreService.TryToStorage('x', typeof(string), out var fromChar));
            Assert.Equal("x", fromChar);
            Assert.True(DdsStoreService.TryToStorage(null, typeof(DateTime), out var fromNull));
            Assert.Null(fromNull);
        }

        [Fact]
        public void Values_that_do_not_fit_their_column_are_refused()
        {
            Assert.False(DdsStoreService.TryToStorage(long.MaxValue, typeof(int), out _));
            Assert.False(DdsStoreService.TryToStorage(1, typeof(bool), out _));
            Assert.False(DdsStoreService.TryToStorage("2026-01-01", typeof(DateTime), out _));
            Assert.False(DdsStoreService.TryToStorage(1, null, out _));
        }

        [Fact]
        public void A_raw_save_rejects_a_changed_ItemType_and_collection()
        {
            var raw = new[]
            {
                new RawProperty("TotalCount", "Inline", "System.Nullable`1[[System.Int32, mscorlib]], mscorlib", "Integer01", 1),
                new RawProperty("Errors", "Collection", "Missing.List, Missing")
            };
            var original = System.Text.Json.Nodes.JsonNode.Parse("""{"Id":"1:00000000-0000-0000-0000-000000000001","ItemType":"X, Y","TotalCount":null,"Errors":[{"Index":-1}]}""")!.AsObject();

            var ok = new DdsItemConverter().Convert("""{"Id":"1:00000000-0000-0000-0000-000000000001","ItemType":"X, Y","TotalCount":42,"Errors":[{"Index":-1}]}""", original, DdsStoreService.DescribeRaw(raw));
            Assert.True(ok.Success);
            Assert.Equal(42, ok.Changes["TotalCount"]);

            var bad = new DdsItemConverter().Convert("""{"Id":"1:00000000-0000-0000-0000-000000000001","ItemType":"Z","TotalCount":null,"Errors":[]}""", original, DdsStoreService.DescribeRaw(raw));
            Assert.False(bad.Success);
            Assert.Contains(bad.Errors, e => e.Field == "ItemType");
            Assert.Contains(bad.Errors, e => e.Field == "Errors");
        }

        [Fact]
        public void Search_pattern_is_contains_with_the_terms_own_wildcards_taken_literally()
        {
            Assert.Equal("%abc%", RawStoreReader.LikePattern("abc"));
            Assert.Equal("%50[%] [_]x [[]y]%", RawStoreReader.LikePattern("50% _x [y]"));
        }

        [Fact]
        public void Search_skips_binary_columns_and_shows_booleans_and_dates_as_the_explorer_does()
        {
            Assert.Null(RawStoreReader.SearchExpression("v.[Data]", "varbinary"));
            Assert.Contains("N'true'", RawStoreReader.SearchExpression("v.[Flag]", "bit"));
            Assert.StartsWith("convert(nvarchar(50), v.[When], 126)", RawStoreReader.SearchExpression("v.[When]", "datetime2"));
            Assert.StartsWith("cast(v.[Name] as nvarchar(max))", RawStoreReader.SearchExpression("v.[Name]", "nvarchar"));
            Assert.EndsWith("collate Latin1_General_100_CI_AS", RawStoreReader.SearchExpression("v.[Name]", "nvarchar"));
        }
    }
}
