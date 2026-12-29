using Xunit;

// Every test class starts the service, which migrates the database. On an empty one, as in CI, several at once collide.
[assembly: CollectionBehavior(DisableTestParallelization = true)]
