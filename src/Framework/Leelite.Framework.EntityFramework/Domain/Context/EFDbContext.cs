using System.Data;
using System.Data.Common;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Leelite.Framework.Domain.Context
{
    public class EFDbContext : DbContext, IDbContext
    {
        public EFDbContext(DbContextOptions options) : base(options) { }

        public DbConnection GetConnection()
        {
            return Database.GetDbConnection();
        }

        public DbTransaction BeginTransaction(IsolationLevel isolationLevel)
        {
            return Database.BeginTransaction(isolationLevel).GetDbTransaction();
        }

        public async Task<DbTransaction> BeginTransactionAsync(IsolationLevel isolationLevel, CancellationToken cancellationToken = default)
        {
            var transaction = await Database.BeginTransactionAsync(isolationLevel, cancellationToken);

            return transaction.GetDbTransaction();
        }

        public void CommitTransaction()
        {
            Database.CommitTransaction();
        }

        public void RollbackTransaction()
        {
            // 仅在确有活动事务时回滚：UoW 汇总回滚会遍历所有 context，
            // 对未开启事务的 context 直接调用会抛"no active transactions"而掩盖原始异常
            if (Database.CurrentTransaction != null)
            {
                Database.RollbackTransaction();
            }
        }

        public void UseTransaction(DbTransaction transaction)
        {
            Database.UseTransaction(transaction);
        }
    }
}
