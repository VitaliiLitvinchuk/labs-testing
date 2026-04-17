using Lab5.Data;
using Lab5.Data.Models;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Shouldly;
using Xunit;

namespace Lab5.Tests;

/// <summary>
/// Task 2 — Tests using SQLite in-memory provider for relational constraint validation.
/// SQLite enforces foreign keys, unique constraints, and cascade deletes — unlike InMemory.
/// 
/// Behavior differences between InMemory and SQLite (documented):
/// - InMemory does NOT enforce foreign key constraints; SQLite DOES.
/// - InMemory does NOT enforce unique index constraints; SQLite DOES.  
/// - InMemory does NOT perform cascade deletes automatically; SQLite DOES (when configured).
/// - InMemory does NOT support transactions; SQLite DOES.
/// - InMemory does NOT support raw SQL or stored procedures; SQLite has limited support.
/// </summary>
public class SqliteTests
{
    private (AppDbContext context, SqliteConnection connection) CreateSqliteContext()
    {
        var connection = new SqliteConnection("DataSource=:memory:");
        connection.Open();

        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(connection)
            .Options;

        var context = new AppDbContext(options);
        context.Database.EnsureCreated(); // applies the schema
        return (context, connection);
    }

    /// <summary>
    /// Test 1: Foreign key constraint — enrolling with non-existing student/course should throw.
    /// In contrast, InMemory would allow this insert without errors.
    /// </summary>
    [Fact]
    public async Task ForeignKey_EnrollingInNonExistingCourse_Throws()
    {
        // Arrange
        var (context, connection) = CreateSqliteContext();
        using (connection)
        using (context)
        {
            var enrollment = new Enrollment
            {
                StudentId = 999, // does not exist
                CourseId = 999,  // does not exist
                Grade = 85
            };

            // Act & Assert
            context.Enrollments.Add(enrollment);
            var exception = await Should.ThrowAsync<DbUpdateException>(
                () => context.SaveChangesAsync());
            exception.ShouldNotBeNull();
        }
    }

    /// <summary>
    /// Test 2: Unique constraint on Student.Email — duplicate email should throw.
    /// InMemory would silently allow duplicate emails.
    /// </summary>
    [Fact]
    public async Task UniqueConstraint_DuplicateEmail_Throws()
    {
        // Arrange
        var (context, connection) = CreateSqliteContext();
        using (connection)
        using (context)
        {
            var student1 = new Student
            {
                FullName = "Alice",
                Email = "dup@test.com",
                EnrollmentDate = DateTime.UtcNow
            };
            var student2 = new Student
            {
                FullName = "Bob",
                Email = "dup@test.com", // same email
                EnrollmentDate = DateTime.UtcNow
            };

            context.Students.Add(student1);
            await context.SaveChangesAsync();
            context.Students.Add(student2);

            // Act & Assert
            await Should.ThrowAsync<DbUpdateException>(
                () => context.SaveChangesAsync());
        }
    }

    /// <summary>
    /// Test 3: Cascade delete — deleting a student should automatically remove their enrollments.
    /// InMemory requires manual deletion of related records.
    /// </summary>
    [Fact]
    public async Task CascadeDelete_DeletingStudent_RemovesEnrollments()
    {
        // Arrange
        var (context, connection) = CreateSqliteContext();
        using (connection)
        using (context)
        {
            var course = new Course { Title = "CS101", Credits = 3 };
            var student = new Student
            {
                FullName = "Charlie",
                Email = "charlie@test.com",
                EnrollmentDate = DateTime.UtcNow,
                Enrollments = new List<Enrollment>
                {
                    new Enrollment { Course = course, Grade = 88 }
                }
            };
            context.Students.Add(student);
            await context.SaveChangesAsync();

            // Act
            context.Students.Remove(student);
            await context.SaveChangesAsync();

            // Assert
            var enrollments = await context.Enrollments.ToListAsync();
            enrollments.ShouldBeEmpty();
        }
    }

    /// <summary>
    /// Test 4: Transaction rollback — SQLite supports real transactions.
    /// InMemory does NOT support transactions (they are no-ops).
    /// This test verifies that a rolled-back transaction does not persist data.
    /// </summary>
    [Fact]
    public async Task Transaction_Rollback_DoesNotPersistData()
    {
        // Arrange
        var (context, connection) = CreateSqliteContext();
        using (connection)
        using (context)
        {
            // Act — start a transaction, add a student, then roll back
            using var transaction = await context.Database.BeginTransactionAsync();

            context.Students.Add(new Student
            {
                FullName = "Should Not Persist",
                Email = "rollback@test.com",
                EnrollmentDate = DateTime.UtcNow
            });
            await context.SaveChangesAsync();

            // Roll back the transaction
            await transaction.RollbackAsync();

            // Assert — student should not exist after rollback
            // Need a new context to avoid cached entities
            var options = new DbContextOptionsBuilder<AppDbContext>()
                .UseSqlite(connection)
                .Options;
            using var freshContext = new AppDbContext(options);

            var students = await freshContext.Students.ToListAsync();
            students.ShouldBeEmpty();
        }
    }

    /// <summary>
    /// Test 5: Cascade delete on Course — deleting a course removes its enrollments.
    /// Verifies the OnDelete(Cascade) on Course -> Enrollments relationship.
    /// </summary>
    [Fact]
    public async Task CascadeDelete_DeletingCourse_RemovesEnrollments()
    {
        // Arrange
        var (context, connection) = CreateSqliteContext();
        using (connection)
        using (context)
        {
            var course = new Course { Title = "Physics", Credits = 4 };
            var student = new Student
            {
                FullName = "Diana",
                Email = "diana@test.com",
                EnrollmentDate = DateTime.UtcNow,
                Enrollments = new List<Enrollment>
                {
                    new Enrollment { Course = course, Grade = 92 }
                }
            };
            context.Students.Add(student);
            await context.SaveChangesAsync();

            // Act
            context.Courses.Remove(course);
            await context.SaveChangesAsync();

            // Assert
            var enrollments = await context.Enrollments.ToListAsync();
            enrollments.ShouldBeEmpty();
        }
    }
}
