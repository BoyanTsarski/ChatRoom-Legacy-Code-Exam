using System.Linq;
using System.Threading.Tasks;

using ChatRoom.Data;
using ChatRoom.Services;
using ChatRoom.Services.Contracts;
using ChatRoom.Services.Models.ChatRoom;

using Microsoft.EntityFrameworkCore;

using NUnit.Framework;

namespace ChatRoom.Tests
{
    [TestFixture]
    public class ChatServiceTests : UnitTestsBase
    {
        private IChatService chatService;

        [SetUp]
        public void SetUp()
        {
            this.chatService = new ChatService(this.dbContext);
        }

        [Test]
        public async Task Test_GetChatDetails_ReturnsCorrectInfo()
        {
            // Arrange
            this.dbContext.Messages.AddRange(
                new Message
                {
                    Content = "First message",
                    ChatRoomId = this.testDb.LondonChatRoom.Id,
                    OwnerId = this.testDb.GuestUser.Id,
                },
                new Message
                {
                    Content = "Second message",
                    ChatRoomId = this.testDb.LondonChatRoom.Id,
                    OwnerId = this.testDb.GuestUserTwo.Id,
                },
                new Message
                {
                    Content = "Message in another room",
                    ChatRoomId = this.testDb.UniChatRoom.Id,
                    OwnerId = this.testDb.GuestUser.Id,
                });
            await this.dbContext.SaveChangesAsync();

            // Act
            ChatRoomViewModel details = await this.chatService
                .GetChatDetailsAsync(this.testDb.LondonChatRoom.Id, this.testDb.GuestUser.Id);

            // Assert
            Assert.That(details, Is.Not.Null);
            Assert.Multiple(() =>
            {
                Assert.That(details.Id, Is.EqualTo(this.testDb.LondonChatRoom.Id));
                Assert.That(details.OwnerId, Is.EqualTo(this.testDb.GuestUser.Id));
                Assert.That(details.CurrentUser, Is.EqualTo(this.testDb.GuestUser.UserName));
                Assert.That(details.Members, Is.EquivalentTo(new[]
                {
                    this.testDb.GuestUser.UserName,
                    this.testDb.GuestUserTwo.UserName,
                }));
                Assert.That(details.Messages.Select(m => m.Content),
                    Is.EqualTo(new[] { "First message", "Second message" }));
                Assert.That(details.Messages.Select(m => m.Owner),
                    Is.EqualTo(new[] { this.testDb.GuestUser.UserName, this.testDb.GuestUserTwo.UserName }));
            });
        }

        [Test]
        public async Task Test_GetChatDetails_InvalidRoom_ReturnsNull()
        {
            ChatRoomViewModel details = await this.chatService
                .GetChatDetailsAsync(-1, this.testDb.GuestUser.Id);

            Assert.That(details, Is.Null);
        }

        [Test]
        public async Task Test_ExistsAndIsMember_ReturnCorrectValues()
        {
            int londonId = this.testDb.LondonChatRoom.Id;

            bool londonExists = await this.chatService.ExistsAsync(londonId);
            bool missingExists = await this.chatService.ExistsAsync(-1);
            bool guestTwoIsMember = await this.chatService.IsMemberAsync(londonId, this.testDb.GuestUserTwo.Id);
            bool mariaIsMember = await this.chatService.IsMemberAsync(londonId, this.testDb.UserMaria.Id);

            Assert.Multiple(() =>
            {
                Assert.That(londonExists, Is.True);
                Assert.That(missingExists, Is.False);
                Assert.That(guestTwoIsMember, Is.True);
                Assert.That(mariaIsMember, Is.False);
            });
        }

        [Test]
        public async Task Test_GetChatRoom_ReturnsCorrectInfo()
        {
            ChatRoomModel room = await this.chatService.GetChatRoomAsync(this.testDb.UniChatRoom.Id);
            ChatRoomModel missing = await this.chatService.GetChatRoomAsync(-1);

            Assert.That(room, Is.Not.Null);
            Assert.Multiple(() =>
            {
                Assert.That(room.Id, Is.EqualTo(this.testDb.UniChatRoom.Id));
                Assert.That(room.Name, Is.EqualTo(this.testDb.UniChatRoom.Name));
                Assert.That(room.OwnerId, Is.EqualTo(this.testDb.GuestUserTwo.Id));
                Assert.That(room.Owner, Is.EqualTo(this.testDb.GuestUserTwo.UserName));
                Assert.That(missing, Is.Null);
            });
        }

        [Test]
        public async Task Test_SaveChatRoom_AddsCorrectly()
        {
            // Arrange
            int roomsBefore = await this.dbContext.ChatRooms.CountAsync();

            // Act
            int newRoomId = await this.chatService
                .SaveChatRoomAsync("Maria's Room", this.testDb.UserMaria.Id);

            // Assert: check the persisted data through a fresh context
            using ApplicationDbContext assertContext = this.testDb.CreateDbContext();

            int roomsAfter = await assertContext.ChatRooms.CountAsync();
            Data.ChatRoom room = await assertContext.ChatRooms
                .Include(c => c.Members)
                .FirstOrDefaultAsync(c => c.Id == newRoomId);

            Assert.That(room, Is.Not.Null);
            Assert.Multiple(() =>
            {
                Assert.That(roomsAfter, Is.EqualTo(roomsBefore + 1));
                Assert.That(room.Name, Is.EqualTo("Maria's Room"));
                Assert.That(room.OwnerId, Is.EqualTo(this.testDb.UserMaria.Id));
                Assert.That(room.Members.Select(m => m.ChatUserId),
                    Is.EqualTo(new[] { this.testDb.UserMaria.Id }));
            });
        }

        [Test]
        public async Task Test_DeleteChatRoom_RemovesCorrectly()
        {
            // Arrange
            int londonId = this.testDb.LondonChatRoom.Id;
            this.dbContext.Messages.Add(new Message
            {
                Content = "To be deleted",
                ChatRoomId = londonId,
                OwnerId = this.testDb.GuestUser.Id,
            });
            await this.dbContext.SaveChangesAsync();

            // Act
            bool deleted = await this.chatService.DeleteChatRoomAsync(londonId);

            // Assert
            using ApplicationDbContext assertContext = this.testDb.CreateDbContext();

            bool roomLeft = await assertContext.ChatRooms.AnyAsync(c => c.Id == londonId);
            bool membershipsLeft = await assertContext.ChatRoomsUsers.AnyAsync(cu => cu.ChatRoomId == londonId);
            bool messagesLeft = await assertContext.Messages.AnyAsync(m => m.ChatRoomId == londonId);
            bool otherRoomLeft = await assertContext.ChatRooms.AnyAsync(c => c.Id == this.testDb.UniChatRoom.Id);

            Assert.Multiple(() =>
            {
                Assert.That(deleted, Is.True);
                Assert.That(roomLeft, Is.False);
                Assert.That(membershipsLeft, Is.False);
                Assert.That(messagesLeft, Is.False);
                Assert.That(otherRoomLeft, Is.True);
            });
        }

        [Test]
        public async Task Test_DeleteChatRoom_InvalidRoom_ReturnsFalse()
        {
            int roomsBefore = await this.dbContext.ChatRooms.CountAsync();

            bool deleted = await this.chatService.DeleteChatRoomAsync(-1);
            int roomsAfter = await this.dbContext.ChatRooms.CountAsync();

            Assert.Multiple(() =>
            {
                Assert.That(deleted, Is.False);
                Assert.That(roomsAfter, Is.EqualTo(roomsBefore));
            });
        }

        [Test]
        public async Task Test_EditChatRoom_ChangesCorrectly()
        {
            // Act
            bool edited = await this.chatService
                .EditChatRoomAsync(this.testDb.LondonChatRoom.Id, "Trip to Paris");

            // Assert
            using ApplicationDbContext assertContext = this.testDb.CreateDbContext();
            Data.ChatRoom room = await assertContext.ChatRooms.FindAsync(this.testDb.LondonChatRoom.Id);

            Assert.Multiple(() =>
            {
                Assert.That(edited, Is.True);
                Assert.That(room.Name, Is.EqualTo("Trip to Paris"));
                Assert.That(room.OwnerId, Is.EqualTo(this.testDb.GuestUser.Id));
            });
        }

        [Test]
        public async Task Test_EditChatRoom_InvalidRoom_ReturnsFalse()
        {
            bool edited = await this.chatService.EditChatRoomAsync(-1, "Does not exist");
            bool created = await this.dbContext.ChatRooms.AnyAsync(c => c.Name == "Does not exist");

            Assert.Multiple(() =>
            {
                Assert.That(edited, Is.False);
                Assert.That(created, Is.False);
            });
        }
    }
}
