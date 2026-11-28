namespace PlayOn.Services.Constants
{
    /// <summary>
    /// SQL Server error numbers that the services handle.
    /// </summary>
    public static class SqlServerErrorNumbers
    {
        /// <summary>
        /// Cannot insert a duplicate key row in a unique index.
        /// </summary>
        public const int UniqueIndexViolation = 2601;

        /// <summary>
        /// Violation of a unique or primary key constraint.
        /// </summary>
        public const int UniqueConstraintViolation = 2627;

        /// <summary>
        /// The transaction was chosen as a deadlock victim.
        /// </summary>
        public const int Deadlock = 1205;

        /// <summary>
        /// The lock request time out period was exceeded.
        /// </summary>
        public const int LockTimeout = 1222;
    }
}
