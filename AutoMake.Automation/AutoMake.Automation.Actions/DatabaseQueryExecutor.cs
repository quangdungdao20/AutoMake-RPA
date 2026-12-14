using System;
using System.Collections.Generic;
using System.Data.Common;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Data.SqlClient;
using MongoDB.Bson;
using MongoDB.Driver;
using MySqlConnector;
using Npgsql;
using Oracle.ManagedDataAccess.Client;
using AutoMake.Abstractions.Enums;
using AutoMake.Abstractions.Interfaces;
using AutoMake.Abstractions.Models;
using AutoMake.Abstractions.Security;

namespace AutoMake.Automation.Actions;

public sealed class DatabaseQueryExecutor(IVariableService variables) : IStepExecutor
{
	public StepType SupportedType => StepType.DatabaseQuery;

	public async Task<StepResult> ExecuteAsync(WorkflowStep step, JobContext context, CancellationToken ct = default(CancellationToken))
	{
		Stopwatch sw = Stopwatch.StartNew();
		string parameter = GetParameter(step, "provider", "SQL Server");
		string parameter2 = GetParameter(step, "connectionString", "");
		string parameter3 = GetParameter(step, "connectionEnvironmentVariable", "");
		string parameter4 = GetParameter(step, "userName", "");
		string parameter5 = GetParameter(step, "databaseName", "");
		string parameter6 = GetParameter(step, "tableName", "");
		object value;
		string sqlCommand = ((!step.Parameters.TryGetValue("sqlCommand", out value)) ? "" : (value?.ToString() ?? ""));
		string resultMode = GetParameter(step, "resultMode", "Table");
		string selectedColumns = GetParameter(step, "selectedColumns", "");
		string columnName = GetParameter(step, "columnName", "");
		string columnValueMode = GetParameter(step, "columnValueMode", "FirstValue");
		string outputVariable = GetParameter(step, "outputVariable", "dbResult");
		string tableTitle = GetParameter(step, "tableTitle", "Database Query");
		string text = (string.IsNullOrWhiteSpace(parameter3) ? null : (Environment.GetEnvironmentVariable(parameter3) ?? Environment.GetEnvironmentVariable(parameter3, EnvironmentVariableTarget.User) ?? Environment.GetEnvironmentVariable(parameter3, EnvironmentVariableTarget.Machine)));
		if (string.IsNullOrWhiteSpace(parameter2) && string.IsNullOrWhiteSpace(text))
		{
			return StepResult.Fail(step.Id, step.Name, "Connection String is required");
		}
		if (parameter != "MongoDB" && string.IsNullOrWhiteSpace(sqlCommand))
		{
			return StepResult.Fail(step.Id, step.Name, "SQL command is required");
		}
		bool flag;
		switch (parameter)
		{
		case "SQL Server":
		case "Oracle":
		case "MySQL":
		case "PostgreSQL":
		case "MongoDB":
			flag = true;
			break;
		default:
			flag = false;
			break;
		}
		if (!flag)
		{
			return StepResult.Fail(step.Id, step.Name, "Unsupported database provider: '" + parameter + "'");
		}
		if (parameter != "MongoDB" && sqlCommand.Contains("{{table}}", StringComparison.OrdinalIgnoreCase))
		{
			if (string.IsNullOrWhiteSpace(parameter6))
			{
				return StepResult.Fail(step.Id, step.Name, "Table is required because SQL Command uses {{table}}");
			}
			if (!IsValidTableName(parameter6))
			{
				return StepResult.Fail(step.Id, step.Name, "Table contains invalid characters");
			}
			sqlCommand = sqlCommand.Replace("{{table}}", parameter6, StringComparison.OrdinalIgnoreCase);
		}
		string text2 = resultMode;
		if ((!(text2 == "Table") && !(text2 == "Column")) || 1 == 0)
		{
			return StepResult.Fail(step.Id, step.Name, "Unsupported result mode: '" + resultMode + "'");
		}
		if (resultMode == "Column" && string.IsNullOrWhiteSpace(columnName))
		{
			return StepResult.Fail(step.Id, step.Name, "Column name is required in Column mode");
		}
		text2 = columnValueMode;
		if ((!(text2 == "FirstValue") && !(text2 == "AllValues")) || 1 == 0)
		{
			return StepResult.Fail(step.Id, step.Name, "Unsupported column value mode: '" + columnValueMode + "'");
		}
		if (parameter == "MongoDB")
		{
			if (string.IsNullOrWhiteSpace(parameter5))
			{
				return StepResult.Fail(step.Id, step.Name, "Database name is required for MongoDB");
			}
			if (string.IsNullOrWhiteSpace(parameter6))
			{
				return StepResult.Fail(step.Id, step.Name, "Table (collection name) is required for MongoDB");
			}
			try
			{
				string password = CredentialStore.Read("Database", step.Id);
				(List<string>, List<List<string>>) tuple = await QueryMongoAsync(text ?? parameter2, parameter4, password, parameter5, parameter6, sqlCommand, 0, ct).ConfigureAwait(continueOnCapturedContext: false);
				List<string> allColumns = tuple.Item1;
				List<List<string>> item = tuple.Item2;
				List<string> list = SelectColumns(allColumns, resultMode, selectedColumns, columnName);
				List<int> ordinals = list.Select((string name) => FindOrdinal(allColumns, name)).ToList();
				List<List<string>> list2 = item.Select((List<string> row) => ordinals.Select((int o) => row[o]).ToList()).ToList();
				object value2 = StoreResult(variables, resultMode, columnValueMode, outputVariable, tableTitle, list, list2);
				variables.Set("dbRowCount", list2.Count);
				variables.Set("dbColumnCount", list.Count);
				StepResult stepResult = StepResult.Ok(step.Id, step.Name, sw.Elapsed);
				stepResult.Outputs[outputVariable] = value2;
				stepResult.Outputs["dbRowCount"] = list2.Count;
				stepResult.Outputs["dbColumnCount"] = list.Count;
				return stepResult;
			}
			catch (InvalidOperationException ex)
			{
				return StepResult.Fail(step.Id, step.Name, ex.Message, ex);
			}
			catch (Exception ex2)
			{
				return StepResult.Fail(step.Id, step.Name, "MongoDB query failed: " + ex2.Message, ex2);
			}
		}
		try
		{
			string password2 = CredentialStore.Read("Database", step.Id);
			string connectionString = BuildConnectionString(parameter, text ?? parameter2, parameter4, password2, parameter5, text != null);
			StepResult result;
			await using (DbConnection connection = CreateConnection(parameter, connectionString))
			{
				await connection.OpenAsync(ct).ConfigureAwait(continueOnCapturedContext: false);
				StepResult stepResult5;
				await using (DbCommand command = connection.CreateCommand())
				{
					command.CommandText = sqlCommand;
					command.CommandTimeout = Math.Max(1, ((step.TimeoutMs > 0) ? step.TimeoutMs : 30000) / 1000);
					DbDataReader reader = await command.ExecuteReaderAsync(ct).ConfigureAwait(continueOnCapturedContext: false);
					StepResult stepResult3;
					try
					{
						if (reader.FieldCount == 0)
						{
							variables.Set("dbAffectedRows", reader.RecordsAffected);
							variables.Set(outputVariable, reader.RecordsAffected);
							StepResult stepResult2 = StepResult.Ok(step.Id, step.Name, sw.Elapsed);
							stepResult2.Outputs[outputVariable] = reader.RecordsAffected;
							stepResult2.Outputs["dbAffectedRows"] = reader.RecordsAffected;
							stepResult3 = stepResult2;
						}
						else
						{
							List<string> allColumns2 = Enumerable.Range(0, reader.FieldCount).Select(reader.GetName).ToList();
							List<string> columns = SelectColumns(allColumns2, resultMode, selectedColumns, columnName);
							List<int> ordinals2 = columns.Select((string name) => FindOrdinal(allColumns2, name)).ToList();
							List<List<string?>> rows = new List<List<string>>();
							while (await reader.ReadAsync(ct).ConfigureAwait(continueOnCapturedContext: false))
							{
								rows.Add(ordinals2.Select((int ordinal) => (!reader.IsDBNull(ordinal)) ? FormatValue(reader.GetValue(ordinal)) : null).ToList());
							}
							object value3 = StoreResult(variables, resultMode, columnValueMode, outputVariable, tableTitle, columns, rows);
							variables.Set("dbRowCount", rows.Count);
							variables.Set("dbColumnCount", columns.Count);
							StepResult stepResult4 = StepResult.Ok(step.Id, step.Name, sw.Elapsed);
							stepResult4.Outputs[outputVariable] = value3;
							stepResult4.Outputs["dbRowCount"] = rows.Count;
							stepResult4.Outputs["dbColumnCount"] = columns.Count;
							stepResult3 = stepResult4;
						}
					}
					finally
					{
						if (reader != null)
						{
							await reader.DisposeAsync();
						}
					}
					stepResult5 = stepResult3;
				}
				result = stepResult5;
			}
			return result;
		}
		catch (DbException ex3)
		{
			return StepResult.Fail(step.Id, step.Name, "Database query failed: " + ex3.Message, ex3);
		}
		catch (InvalidOperationException ex4)
		{
			return StepResult.Fail(step.Id, step.Name, ex4.Message, ex4);
		}
		catch (ArgumentException ex5)
		{
			return StepResult.Fail(step.Id, step.Name, "Invalid database configuration: " + ex5.Message, ex5);
		}
	}

	internal static object? StoreResult(IVariableService variables, string resultMode, string columnValueMode, string outputVariable, string tableTitle, List<string> columns, List<List<string?>> rows)
	{
		if (resultMode == "Column")
		{
			List<string> list = rows.Select((List<string> row) => row[0]).ToList();
			object obj = ((columnValueMode == "FirstValue") ? list.FirstOrDefault() : JsonSerializer.Serialize(list));
			variables.Set(outputVariable, obj);
			return obj;
		}
		variables.SetTableData(tableTitle, columns, rows);
		string text = JsonSerializer.Serialize(rows.Select((List<string> row) => columns.Select((string column, int index) => new
		{
			column = column,
			value = row[index]
		}).ToDictionary(item => item.column, item => item.value, StringComparer.OrdinalIgnoreCase)));
		variables.Set(outputVariable, text);
		return text;
	}

	public static async Task<DatabaseQueryPreview> TestQueryAsync(string stepId, string provider, string baseConnectionString, string userName, string databaseName, string tableName, string sqlCommand, CancellationToken ct = default(CancellationToken))
	{
		if (string.IsNullOrWhiteSpace(baseConnectionString))
		{
			throw new InvalidOperationException("Connection String is required");
		}
		if (provider != "MongoDB" && string.IsNullOrWhiteSpace(sqlCommand))
		{
			throw new InvalidOperationException("SQL Command is required");
		}
		bool flag;
		switch (provider)
		{
		case "SQL Server":
		case "Oracle":
		case "MySQL":
		case "PostgreSQL":
		case "MongoDB":
			flag = true;
			break;
		default:
			flag = false;
			break;
		}
		if (!flag)
		{
			throw new InvalidOperationException("Unsupported database provider: '" + provider + "'");
		}
		if (provider == "MongoDB")
		{
			if (string.IsNullOrWhiteSpace(databaseName))
			{
				throw new InvalidOperationException("Database name is required for MongoDB");
			}
			if (string.IsNullOrWhiteSpace(tableName))
			{
				throw new InvalidOperationException("Table (collection name) is required for MongoDB");
			}
			Stopwatch mongoSw = Stopwatch.StartNew();
			string password = CredentialStore.Read("Database", stepId);
			var (columns, rows) = await QueryMongoAsync(baseConnectionString, userName, password, databaseName, tableName, sqlCommand, 20, ct).ConfigureAwait(continueOnCapturedContext: false);
			return new DatabaseQueryPreview(columns, rows, null, mongoSw.Elapsed);
		}
		if (sqlCommand.Contains("{{table}}", StringComparison.OrdinalIgnoreCase))
		{
			if (string.IsNullOrWhiteSpace(tableName))
			{
				throw new InvalidOperationException("Table is required because SQL Command uses {{table}}");
			}
			if (!IsValidTableName(tableName))
			{
				throw new InvalidOperationException("Table contains invalid characters");
			}
			sqlCommand = sqlCommand.Replace("{{table}}", tableName, StringComparison.OrdinalIgnoreCase);
		}
		Stopwatch sw = Stopwatch.StartNew();
		string password2 = CredentialStore.Read("Database", stepId);
		string connectionString = BuildConnectionString(provider, baseConnectionString, userName, password2, databaseName);
		DatabaseQueryPreview result;
		await using (DbConnection connection = CreateConnection(provider, connectionString))
		{
			await connection.OpenAsync(ct).ConfigureAwait(continueOnCapturedContext: false);
			DatabaseQueryPreview databaseQueryPreview2;
			await using (DbCommand command = connection.CreateCommand())
			{
				command.CommandText = sqlCommand;
				command.CommandTimeout = 10;
				DbDataReader reader = await command.ExecuteReaderAsync(ct).ConfigureAwait(continueOnCapturedContext: false);
				DatabaseQueryPreview databaseQueryPreview;
				try
				{
					if (reader.FieldCount == 0)
					{
						databaseQueryPreview = new DatabaseQueryPreview(new List<string>(), new List<List<string>>(), reader.RecordsAffected, sw.Elapsed);
					}
					else
					{
						List<string> columns2 = Enumerable.Range(0, reader.FieldCount).Select(reader.GetName).ToList();
						List<List<string?>> rows2 = new List<List<string>>();
						while (true)
						{
							flag = rows2.Count < 20;
							if (flag)
							{
								flag = await reader.ReadAsync(ct).ConfigureAwait(continueOnCapturedContext: false);
							}
							if (!flag)
							{
								break;
							}
							rows2.Add((from index in Enumerable.Range(0, reader.FieldCount)
								select (!reader.IsDBNull(index)) ? FormatValue(reader.GetValue(index)) : null).ToList());
						}
						databaseQueryPreview = new DatabaseQueryPreview(columns2, rows2, null, sw.Elapsed);
					}
				}
				finally
				{
					if (reader != null)
					{
						await reader.DisposeAsync();
					}
				}
				databaseQueryPreview2 = databaseQueryPreview;
			}
			result = databaseQueryPreview2;
		}
		return result;
	}

	private static DbConnection CreateConnection(string provider, string connectionString)
	{
		return provider switch
		{
			"SQL Server" => new SqlConnection(connectionString), 
			"Oracle" => new OracleConnection(connectionString), 
			"MySQL" => new MySqlConnection(connectionString), 
			"PostgreSQL" => new NpgsqlConnection(connectionString),
			_ => throw new ArgumentException("Unsupported database provider: '" + provider + "'", "provider"), 
		};
	}

	private static async Task<(List<string> Columns, List<List<string?>> Rows)> QueryMongoAsync(string connectionString, string userName, string? password, string databaseName, string collectionName, string filterJson, int limit, CancellationToken ct)
	{
		string text = connectionString.Trim();
		if (!text.Contains("://"))
		{
			text = "mongodb://" + text;
		}
		MongoClientSettings mongoClientSettings = MongoClientSettings.FromConnectionString(text);
		mongoClientSettings.ServerSelectionTimeout = TimeSpan.FromSeconds(10.0);
		if (!string.IsNullOrWhiteSpace(userName))
		{
			mongoClientSettings.Credential = MongoCredential.CreateCredential("admin", userName, password ?? "");
		}
		using MongoClient client = new MongoClient(mongoClientSettings);
		IMongoCollection<BsonDocument> collection = client.GetDatabase(databaseName).GetCollection<BsonDocument>(collectionName);
		FilterDefinition<BsonDocument> filter = (string.IsNullOrWhiteSpace(filterJson) ? "{}" : filterJson);
		IFindFluent<BsonDocument, BsonDocument> findFluent = collection.Find(filter);
		if (limit > 0)
		{
			findFluent = findFluent.Limit(limit);
		}
		List<BsonDocument> list = await findFluent.ToListAsync(ct).ConfigureAwait(continueOnCapturedContext: false);
		List<string> columns = new List<string>();
		foreach (BsonDocument item2 in list)
		{
			foreach (BsonElement element in item2.Elements)
			{
				if (!columns.Contains(element.Name))
				{
					columns.Add(element.Name);
				}
			}
		}
		if (columns.Count == 0)
		{
			columns.Add("_id");
		}
		BsonValue value;
		List<List<string>> item = list.Select((BsonDocument document) => columns.Select((string column) => (!document.TryGetValue(column, out value)) ? null : BsonValueToString(value)).ToList()).ToList();
		return (Columns: columns, Rows: item);
	}

	private static string? BsonValueToString(BsonValue value)
	{
		if ((object)value != null)
		{
			if (value.IsBsonNull)
			{
				return null;
			}
			if (value.IsBsonDocument || value.IsBsonArray)
			{
				return value.ToJson();
			}
			if (value.IsValidDateTime)
			{
				return value.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture);
			}
		}
		return value.ToString();
	}

	internal static string BuildConnectionString(string provider, string baseConnectionString, string userName, string? password, string databaseName, bool allowEmbeddedPassword = false)
	{
		if (provider == "SQL Server")
		{
			bool num = !baseConnectionString.Contains('=');
			SqlConnectionStringBuilder sqlConnectionStringBuilder = ((!num) ? new SqlConnectionStringBuilder(baseConnectionString) : new SqlConnectionStringBuilder
			{
				DataSource = baseConnectionString.Trim()
			});
			if (num)
			{
				sqlConnectionStringBuilder.TrustServerCertificate = true;
			}
			if (!allowEmbeddedPassword && !string.IsNullOrEmpty(sqlConnectionStringBuilder.Password))
			{
				throw new InvalidOperationException("Do not include Password in Connection String; use the Password field");
			}
			if (!string.IsNullOrWhiteSpace(userName))
			{
				sqlConnectionStringBuilder.UserID = userName;
			}
			if (password != null)
			{
				sqlConnectionStringBuilder.Password = password;
			}
			if (!string.IsNullOrWhiteSpace(databaseName))
			{
				sqlConnectionStringBuilder.InitialCatalog = databaseName;
			}
			return sqlConnectionStringBuilder.ConnectionString;
		}
		if (provider == "MySQL")
		{
			MySqlConnectionStringBuilder mySqlConnectionStringBuilder = (baseConnectionString.Contains('=') ? new MySqlConnectionStringBuilder(baseConnectionString) : new MySqlConnectionStringBuilder
			{
				Server = baseConnectionString.Trim()
			});
			if (!allowEmbeddedPassword && !string.IsNullOrEmpty(mySqlConnectionStringBuilder.Password))
			{
				throw new InvalidOperationException("Do not include Password in Connection String; use the Password field");
			}
			if (!string.IsNullOrWhiteSpace(userName))
			{
				mySqlConnectionStringBuilder.UserID = userName;
			}
			if (password != null)
			{
				mySqlConnectionStringBuilder.Password = password;
			}
			if (!string.IsNullOrWhiteSpace(databaseName))
			{
				mySqlConnectionStringBuilder.Database = databaseName;
			}
			return mySqlConnectionStringBuilder.ConnectionString;
		}
		if (provider == "PostgreSQL")
		{
			NpgsqlConnectionStringBuilder builder = baseConnectionString.Contains('=')
				? new NpgsqlConnectionStringBuilder(baseConnectionString)
				: new NpgsqlConnectionStringBuilder { Host = baseConnectionString.Trim() };
			if (!allowEmbeddedPassword && !string.IsNullOrEmpty(builder.Password))
				throw new InvalidOperationException("Do not include Password in Connection String; use the Password field");
			if (!string.IsNullOrWhiteSpace(userName)) builder.Username = userName;
			if (password != null) builder.Password = password;
			if (!string.IsNullOrWhiteSpace(databaseName)) builder.Database = databaseName;
			return builder.ConnectionString;
		}
		OracleConnectionStringBuilder oracleConnectionStringBuilder = (baseConnectionString.Contains('=') ? new OracleConnectionStringBuilder(baseConnectionString) : new OracleConnectionStringBuilder
		{
			DataSource = baseConnectionString.Trim()
		});
		if (!allowEmbeddedPassword && !string.IsNullOrEmpty(oracleConnectionStringBuilder.Password))
		{
			throw new InvalidOperationException("Do not include Password in Connection String; use the Password field");
		}
		if (!string.IsNullOrWhiteSpace(userName))
		{
			oracleConnectionStringBuilder.UserID = userName;
		}
		if (password != null)
		{
			oracleConnectionStringBuilder.Password = password;
		}
		if (!string.IsNullOrWhiteSpace(databaseName))
		{
			oracleConnectionStringBuilder.DataSource = databaseName;
		}
		return oracleConnectionStringBuilder.ConnectionString;
	}

	private static bool IsValidTableName(string tableName)
	{
		return tableName.Split('.').All((string part) => part.Length > 0 && part.All(delegate(char character)
		{
			bool flag = char.IsLetterOrDigit(character);
			if (!flag)
			{
				bool flag2 = ((character == '#' || character == '$' || character == '_') ? true : false);
				flag = flag2;
			}
			return flag;
		}));
	}

	private static List<string> SelectColumns(List<string> allColumns, string resultMode, string selectedColumns, string columnName)
	{
		List<string> list;
		if (!(resultMode == "Column"))
		{
			list = selectedColumns.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();
		}
		else
		{
			int num = 1;
			list = new List<string>(num);
			CollectionsMarshal.SetCount(list, num);
			CollectionsMarshal.AsSpan(list)[0] = columnName.Trim();
		}
		List<string> list2 = list;
		if (list2.Count == 0)
		{
			return allColumns;
		}
		foreach (string requestedColumn in list2)
		{
			if (!allColumns.Any((string column) => column.Equals(requestedColumn, StringComparison.OrdinalIgnoreCase)))
			{
				throw new InvalidOperationException("Column '" + requestedColumn + "' was not returned by the query");
			}
		}
		return list2.Select((string value) => allColumns.First((string column) => column.Equals(value, StringComparison.OrdinalIgnoreCase))).ToList();
	}

	private static int FindOrdinal(List<string> columns, string columnName)
	{
		return columns.FindIndex((string column) => column.Equals(columnName, StringComparison.OrdinalIgnoreCase));
	}

	private static string FormatValue(object value)
	{
		if (!(value is DateTime dateTime))
		{
			if (value is byte[] inArray)
			{
				return Convert.ToBase64String(inArray);
			}
			return Convert.ToString(value, CultureInfo.InvariantCulture) ?? "";
		}
		return dateTime.ToString("O", CultureInfo.InvariantCulture);
	}

	private string GetParameter(WorkflowStep step, string key, string fallback)
	{
		if (!step.Parameters.TryGetValue(key, out object value))
		{
			return fallback;
		}
		return variables.Resolve(value?.ToString() ?? fallback);
	}
}
