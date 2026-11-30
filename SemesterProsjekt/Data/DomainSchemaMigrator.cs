using Dapper;
using System.Data;

namespace SemesterProsjekt.Data;


/// Tilpasser eldre fagtabeller til datatypene og feltene applikasjonen bruker.
/// Endrer UserId til tekstformat og legger til manglende felt i Match-tabellen.
/// Bruker direkte SQL gjennom Dapper, separat fra Identity-migreringene i EF Core.

public static class DomainSchemaMigrator
{
    // Bare disse tabellene undersøkes for eldre UserId-kolonner.
    private static readonly string[] TablesWithIdentityUserId = ["Needs", "Resources"];

   
    /// Konverterer UserId til tekst i Needs og Resources, oppdaterer Match
    /// og oppretter Notifications ved behov. Eksisterende bruker-ID-er
    /// konverteres til tekst uten å kobles til nye Identity-kontoer.
   
    public static async Task MigrateAsync(IServiceProvider services)
    {
        using var scope = services.CreateScope();

        var connectionFactory = scope.ServiceProvider
            .GetRequiredService<IDbConnectionFactory>();

        using var connection = connectionFactory.CreateConnection();

        foreach (var tableName in TablesWithIdentityUserId)
        {
            const string columnTypeSql = """
                SELECT DATA_TYPE
                FROM INFORMATION_SCHEMA.COLUMNS
                WHERE TABLE_SCHEMA = DATABASE()
                  AND TABLE_NAME = @TableName
                  AND COLUMN_NAME = 'UserId';
                """;

            var currentType = await connection.QuerySingleOrDefaultAsync<string>(
                columnTypeSql,
                new { TableName = tableName });

            if (currentType is null)
            {
                throw new InvalidOperationException(
                    $"Fant ikke UserId-kolonnen i tabellen {tableName}.");
            }

            if (string.Equals(
                currentType,
                "varchar",
                StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            const string foreignKeySql = """
                SELECT kcu.CONSTRAINT_NAME
                FROM INFORMATION_SCHEMA.KEY_COLUMN_USAGE kcu
                INNER JOIN INFORMATION_SCHEMA.TABLE_CONSTRAINTS tc
                    ON tc.CONSTRAINT_SCHEMA = kcu.CONSTRAINT_SCHEMA
                   AND tc.TABLE_NAME = kcu.TABLE_NAME
                   AND tc.CONSTRAINT_NAME = kcu.CONSTRAINT_NAME
                WHERE kcu.TABLE_SCHEMA = DATABASE()
                  AND kcu.TABLE_NAME = @TableName
                  AND kcu.COLUMN_NAME = 'UserId'
                  AND tc.CONSTRAINT_TYPE = 'FOREIGN KEY';
                """;

            var foreignKeys = await connection.QueryAsync<string>(
                foreignKeySql,
                new { TableName = tableName });

            foreach (var foreignKeyName in foreignKeys)
            {
                await connection.ExecuteAsync(
                    $"ALTER TABLE `{tableName}` DROP FOREIGN KEY `{foreignKeyName}`;");
            }
            
            await connection.ExecuteAsync(
                $"ALTER TABLE `{tableName}` MODIFY COLUMN UserId VARCHAR(255) NOT NULL;");
        }

        await MigrateMatchTableAsync(connection);
        await CreateNotificationTableAsync(connection);
    }

   
    /// Oppdaterer kolonner og indekser i Match-tabellen.
    /// Ved opprettelse av MatchedAt hentes verdien fra CreatedAt for eldre rader.
    /// En eldre tildelt mengde på 0 konverteres til NULL for å angi ukjent mengde.
   
    private static async Task MigrateMatchTableAsync(IDbConnection connection)
    {
        if (!await ColumnExistsAsync(connection, "Match", "ProposedByUserId"))
        {
            await connection.ExecuteAsync(
                "ALTER TABLE `Match` ADD COLUMN ProposedByUserId VARCHAR(255) NULL;");
        }

        if (!await ColumnExistsAsync(connection, "Match", "MatchedAt"))
        {
            await connection.ExecuteAsync(
                "ALTER TABLE `Match` ADD COLUMN MatchedAt DATETIME NULL;");
            
            await connection.ExecuteAsync(
                "UPDATE `Match` SET MatchedAt = CreatedAt WHERE MatchedAt IS NULL;");

            await connection.ExecuteAsync(
                "ALTER TABLE `Match` MODIFY COLUMN MatchedAt DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP;");
        }

        if (!await ColumnExistsAsync(connection, "Match", "ResolvedAt"))
        {
            await connection.ExecuteAsync(
                "ALTER TABLE `Match` ADD COLUMN ResolvedAt DATETIME NULL;");
        }

        if (!await ColumnExistsAsync(connection, "Match", "Notes"))
        {
            await connection.ExecuteAsync(
                "ALTER TABLE `Match` ADD COLUMN Notes VARCHAR(500) NULL;");
        }

        if (!await ColumnExistsAsync(connection, "Match", "AssignedQuantity"))
        {
            await connection.ExecuteAsync(
                "ALTER TABLE `Match` ADD COLUMN AssignedQuantity DECIMAL(10,2) NULL;");
        }
        else
        {
            await connection.ExecuteAsync(
                "ALTER TABLE `Match` MODIFY COLUMN AssignedQuantity DECIMAL(10,2) NULL DEFAULT NULL;");
            await connection.ExecuteAsync(
                "UPDATE `Match` SET AssignedQuantity = NULL WHERE AssignedQuantity = 0;");
        }

        if (!await ColumnExistsAsync(connection, "Match", "AssignedUnit"))
        {
            await connection.ExecuteAsync(
                "ALTER TABLE `Match` ADD COLUMN AssignedUnit VARCHAR(50) NULL;");
        }

        var deliveryColumns = new Dictionary<string, string>
        {
            ["DeliveryAt"] = "DATETIME NULL", ["DeliveredAt"] = "DATETIME NULL",
            ["DeliveryLocation"] = "VARCHAR(255) NULL", ["DeliveryContact"] = "VARCHAR(255) NULL",
            ["RequestNeedTitle"] = "VARCHAR(160) NULL", ["RequestResourceTitle"] = "VARCHAR(160) NULL"
        };
        foreach (var column in deliveryColumns)
            if (!await ColumnExistsAsync(connection, "Match", column.Key))
                await connection.ExecuteAsync($"ALTER TABLE `Match` ADD COLUMN `{column.Key}` {column.Value};");

    
        await connection.ExecuteAsync("CREATE INDEX IF NOT EXISTS IX_Match_Need_Resource ON `Match` (NeedId, ResourceId);");
        if (await connection.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM INFORMATION_SCHEMA.STATISTICS WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'Match' AND INDEX_NAME = 'UQ_Match_Need_Resource';") > 0)
            await connection.ExecuteAsync("ALTER TABLE `Match` DROP INDEX UQ_Match_Need_Resource;");
    }

    /// Oppretter varseltabellen dersom den mangler.
    private static async Task CreateNotificationTableAsync(IDbConnection connection)
    {
        await connection.ExecuteAsync("""
            CREATE TABLE IF NOT EXISTS Notifications (
                NotificationId INT AUTO_INCREMENT PRIMARY KEY,
                UserId VARCHAR(255) NOT NULL,
                Message VARCHAR(500) NOT NULL,
                Link VARCHAR (255) NULL,
                IsRead BOOLEAN NOT NULL DEFAULT FALSE,
                CreatedAt DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
                INDEX IX_Notifications_User (UserId, IsRead)
            );
            """);
    }

   
    /// Sjekker om kolonnen finnes i den angitte tabellen i den aktive databasen.

   
    private static async Task<bool> ColumnExistsAsync(
        IDbConnection connection,
        string tableName,
        string columnName)
    {
        const string sql = """
            SELECT COUNT(*)
            FROM INFORMATION_SCHEMA.COLUMNS
            WHERE TABLE_SCHEMA = DATABASE()
              AND TABLE_NAME = @TableName
              AND COLUMN_NAME = @ColumnName;
            """;
        
        return await connection.ExecuteScalarAsync<bool>(sql, new
        {
            TableName = tableName,
            ColumnName = columnName
        });
    }
}
