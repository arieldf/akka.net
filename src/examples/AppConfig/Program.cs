//-----------------------------------------------------------------------
// <copyright file="Program.cs" company="Akka.NET Project">
//     Copyright (C) 2009-2022 Lightbend Inc. <http://www.lightbend.com>
//     Copyright (C) 2013-2025 .NET Foundation <https://github.com/akkadotnet/akka.net>
// </copyright>
//-----------------------------------------------------------------------

#nullable enable
using System;
using System.Configuration;
using System.Text.Json;
using System.Threading.Tasks;
using Akka.Actor;
using Akka.Configuration;
using Akka.Persistence.Embedded;
using Microsoft.Data.Sqlite;

namespace AppConfig
{
    internal static class Program
    {
        public static async Task Main()
        {
            var name = ConfigurationManager.AppSettings["journalConnectionStringName"]
                ?? throw new ConfigurationErrorsException("Set journalConnectionStringName in App.config.");
            var connection = ConfigurationManager.ConnectionStrings[name]?.ConnectionString
                ?? throw new ConfigurationErrorsException($"Missing connection string '{name}' in App.config.");
            var config = ConfigurationFactory.ParseString(
                $"{SqlitePersistence.JournalPluginId}.connection-string = {JsonSerializer.Serialize(connection)}")
                .WithFallback(SqlitePersistence.DefaultConfiguration);

            using var system = ActorSystem.Create("app-config-example", config);
            var journal = system.Settings.Config.GetConfig(SqlitePersistence.JournalPluginId);
            var database = new SqliteConnectionStringBuilder(journal.GetString("connection-string")).DataSource;
            Console.WriteLine($"SQLite journal database: {database}");
            await system.Terminate();
        }
    }
}
