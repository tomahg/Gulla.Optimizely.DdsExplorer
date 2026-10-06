using System;
using System.Collections.Generic;
using System.Data;
using System.Data.Common;
using EPiServer.Data;
using EPiServer.ServiceLocation;

namespace Gulla.Optimizely.DdsExplorer.Services
{
    /// <summary>
    /// Reads a store straight from the DDS tables, for stores whose definition no longer loads —
    /// typically because a property's type came from an assembly that is gone (an add-on that
    /// has been uninstalled, for example). DDS resolves every property type while loading a
    /// definition and, for a collection or reference property whose type cannot be found, crashes
    /// with "Value cannot be null. (Parameter 'key')" instead of falling back.
    /// </summary>
    /// <remarks>
    /// Relies on the SQL Server layout DDS itself uses:
    /// <list type="bullet">
    /// <item><c>tblBigTableStoreConfig</c> / <c>tblBigTableStoreInfo</c> — the definition, with property types as strings and the column each inline property is kept in.</item>
    /// <item><c>[dbo].[VW_{store}]</c> — one view per store: Id, StoreId, ExternalId, ItemType, then one column per inline property.</item>
    /// <item><c>tblBigTable</c> (or the store's own table) — the item's rows, one per <c>Row</c>, which the view reads.</item>
    /// <item><c>tblBigTableReference</c> — collection elements and references, keyed by the item's StoreId and property name.</item>
    /// </list>
    /// The only write is <see cref="UpdateColumns"/>, which sets inline columns the way DDS's own
    /// save procedure does. Values are always passed as parameters. The identifiers that have to be
    /// spliced in, view and table names, are bracket-quoted with <c>]</c> doubled; column names must
    /// also match the DDS column naming.
    /// </remarks>
    public class RawStoreReader
    {
        private readonly ServiceAccessor<IDatabaseExecutor> _database;

        public RawStoreReader(ServiceAccessor<IDatabaseExecutor> database)
        {
            _database = database;
        }

        /// <returns>The active properties in definition order, or null when no store has that name.</returns>
        public IReadOnlyList<RawProperty> GetProperties(string storeName)
        {
            var db = _database();
            return db.Execute(() =>
            {
                using var command = db.CreateCommand();
                command.CommandType = CommandType.Text;
                command.CommandText = @"
declare @storeId bigint;
select @storeId = pkId from tblBigTableStoreConfig where StoreName = @StoreName;
select @storeId;
select PropertyName, PropertyMapType, PropertyType, ColumnName, ColumnRowIndex from tblBigTableStoreInfo
where fkStoreId = @storeId and Active = 1 order by PropertyIndex;";
                AddParameter(command, "StoreName", storeName);

                using var reader = command.ExecuteReader();
                if (!reader.Read() || reader.IsDBNull(0))
                {
                    return (IReadOnlyList<RawProperty>)null;
                }

                reader.NextResult();
                var properties = new List<RawProperty>();
                while (reader.Read())
                {
                    properties.Add(new RawProperty(
                        reader.GetString(0), reader.GetString(1), reader.GetString(2),
                        reader.IsDBNull(3) ? null : reader.GetString(3),
                        reader.IsDBNull(4) ? null : reader.GetInt32(4)));
                }

                return properties;
            });
        }

        public long Count(string storeName)
        {
            var db = _database();
            return db.Execute(() =>
            {
                using var command = db.CreateCommand();
                command.CommandType = CommandType.Text;
                command.CommandText = "select count_big(*) from " + ViewName(storeName);
                return Convert.ToInt64(command.ExecuteScalar());
            });
        }

        public IReadOnlyList<IReadOnlyDictionary<string, object>> GetPage(string storeName, int skip, int take)
        {
            var db = _database();
            return db.Execute(() =>
            {
                using var command = db.CreateCommand();
                command.CommandType = CommandType.Text;
                command.CommandText = "select * from " + ViewName(storeName)
                    + " order by StoreId offset @Skip rows fetch next @Take rows only";
                AddParameter(command, "Skip", skip);
                AddParameter(command, "Take", take);

                using var reader = command.ExecuteReader();
                var rows = new List<IReadOnlyDictionary<string, object>>();
                while (reader.Read())
                {
                    rows.Add(ReadRow(reader));
                }

                return (IReadOnlyList<IReadOnlyDictionary<string, object>>)rows;
            });
        }

        /// <returns>The item's view row, or null when the store has no item with that StoreId.</returns>
        public IReadOnlyDictionary<string, object> GetRow(string storeName, long storeId)
        {
            var db = _database();
            return db.Execute(() =>
            {
                using var command = db.CreateCommand();
                command.CommandType = CommandType.Text;
                command.CommandText = "select * from " + ViewName(storeName) + " where StoreId = @StoreId";
                AddParameter(command, "StoreId", storeId);

                using var reader = command.ExecuteReader();
                return reader.Read() ? ReadRow(reader) : null;
            });
        }

        /// <summary>
        /// The item's collection elements and references, in stored order. <c>Ref</c> is the
        /// referenced item's Identity (storeId:GUID) when the row points at another item.
        /// </summary>
        public IReadOnlyList<IReadOnlyDictionary<string, object>> GetReferences(long storeId)
        {
            var db = _database();
            return db.Execute(() =>
            {
                using var command = db.CreateCommand();
                command.CommandType = CommandType.Text;
                command.CommandText = @"
select r.PropertyName, r.[Index], r.IsKey, r.CollectionType, r.ElementType, r.ElementStoreName,
       r.BooleanValue, r.IntegerValue, r.LongValue, r.DateTimeValue, r.GuidValue, r.FloatValue,
       r.StringValue, r.BinaryValue, r.DecimalValue, r.ExternalIdValue,
       case when r.RefIdValue is null then null
            else cast(r.RefIdValue as varchar(50)) + ':' + upper(cast(i.Guid as varchar(50))) end as Ref
from tblBigTableReference r
left outer join tblBigTableIdentity i on r.RefIdValue = i.pkId
where r.pkId = @StoreId
order by r.PropertyName, r.[Index], r.IsKey desc";
                AddParameter(command, "StoreId", storeId);

                using var reader = command.ExecuteReader();
                var rows = new List<IReadOnlyDictionary<string, object>>();
                while (reader.Read())
                {
                    rows.Add(ReadRow(reader));
                }

                return (IReadOnlyList<IReadOnlyDictionary<string, object>>)rows;
            });
        }

        /// <summary>
        /// Sets inline columns of one item, in a transaction: all of them or none. Each value must
        /// already be of its column's <see cref="StorageType"/>.
        /// </summary>
        /// <exception cref="InvalidOperationException">A row the definition points at does not exist.</exception>
        public void UpdateColumns(string storeName, long storeId, IReadOnlyList<(RawProperty Property, object Value)> changes)
        {
            if (changes.Count == 0)
            {
                return;
            }

            foreach (var change in changes)
            {
                if (StorageType(change.Property.ColumnName) == null || change.Property.ColumnRowIndex == null)
                {
                    throw new ArgumentException("Property " + change.Property.Name + " has no known column.", nameof(changes));
                }
            }

            var db = _database();
            db.ExecuteTransaction(() =>
            {
                string tableName;
                using (var lookup = db.CreateCommand())
                {
                    lookup.CommandType = CommandType.Text;
                    lookup.CommandText = "select TableName from tblBigTableStoreConfig where StoreName = @StoreName";
                    AddParameter(lookup, "StoreName", storeName);
                    tableName = lookup.ExecuteScalar() as string;
                }

                using var command = db.CreateCommand();
                command.CommandType = CommandType.Text;
                AddParameter(command, "StoreName", storeName);
                AddParameter(command, "StoreId", storeId);

                var sql = new System.Text.StringBuilder();
                for (var i = 0; i < changes.Count; i++)
                {
                    var (property, value) = changes[i];
                    sql.Append("update ").Append(TableName(tableName))
                        .Append(" set [").Append(property.ColumnName).Append("] = @Value").Append(i)
                        .Append(" where pkId = @StoreId and StoreName = @StoreName and [Row] = @Row").Append(i).Append(";\n");
                    AddParameter(command, "Value" + i, value);
                    AddParameter(command, "Row" + i, property.ColumnRowIndex.Value);
                }

                command.CommandText = sql.ToString();
                var updated = command.ExecuteNonQuery();
                if (updated != changes.Count)
                {
                    // Thrown inside the transaction, so nothing is kept.
                    throw new InvalidOperationException("Expected to update " + changes.Count + " columns but updated " + updated + ". The item's rows do not match the store definition.");
                }
            });
        }

        private static readonly System.Text.RegularExpressions.Regex ColumnPattern =
            new(@"^(?:Indexed_)?(Boolean|Integer|Long|DateTime|Guid|Float|Decimal|String|Binary)\d+$", System.Text.RegularExpressions.RegexOptions.Compiled);

        /// <summary>
        /// The CLR type a DDS column holds, from its name: String01 holds a string, Indexed_Integer02
        /// an int. Null for a name that is not a DDS column, so such a column is never written.
        /// </summary>
        internal static Type StorageType(string columnName)
        {
            var match = columnName == null ? null : ColumnPattern.Match(columnName);
            if (match == null || !match.Success)
            {
                return null;
            }

            return match.Groups[1].Value switch
            {
                "Boolean" => typeof(bool),
                "Integer" => typeof(int),
                "Long" => typeof(long),
                "DateTime" => typeof(DateTime),
                "Guid" => typeof(Guid),
                "Float" => typeof(double),
                "Decimal" => typeof(decimal),
                "String" => typeof(string),
                _ => typeof(byte[])
            };
        }

        internal static string ViewName(string storeName) => "[dbo].[VW_" + storeName.Replace("]", "]]") + "]";

        internal static string TableName(string tableName) =>
            "[dbo].[" + (string.IsNullOrEmpty(tableName) ? "tblBigTable" : tableName.Replace("]", "]]")) + "]";

        private static Dictionary<string, object> ReadRow(DbDataReader reader)
        {
            var row = new Dictionary<string, object>(StringComparer.Ordinal);
            for (var i = 0; i < reader.FieldCount; i++)
            {
                row[reader.GetName(i)] = reader.IsDBNull(i) ? null : reader.GetValue(i);
            }

            return row;
        }

        private static void AddParameter(DbCommand command, string name, object value)
        {
            var parameter = command.CreateParameter();
            parameter.ParameterName = "@" + name;
            parameter.Value = value ?? DBNull.Value;
            command.Parameters.Add(parameter);
        }
    }

    /// <param name="TypeName">The .NET type as DDS stored it: an assembly-qualified name that may no longer resolve.</param>
    /// <param name="ColumnName">The column of the store's table that holds an inline property, such as String01.</param>
    /// <param name="ColumnRowIndex">Which of the item's rows holds that column: a wide store spreads an item over several.</param>
    public sealed record RawProperty(string Name, string MapType, string TypeName, string ColumnName = null, int? ColumnRowIndex = null);
}
