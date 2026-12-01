using System.Threading.Tasks;

using ChatRoom.Data;
using ChatRoom.Services;
using ChatRoom.Services.Contracts;

using Microsoft.EntityFrameworkCore;

using NUnit.Framework;

namespace ChatRoom.Tests
{
    [TestFixture]
    public class MessageServiceTests : UnitTestsBase
    {
        private IMessageService messageService;

        [SetUp]
        public void SetUp()
        {
            this.messageService = new MessageService(this.dbContext);
        }

        [Test]
        public async Task Test_SaveComment_AddsCorrectly()
        {
            // Arrange
            int messagesBefore = await this.dbContext.Messages.CountAsync();

            // Act
            int messageId = await this.messageService.SaveMessageAsync(
                this.testDb.UniChatRoom.Id, "Hello from the test!", this.testDb.GuestUser.Id);

            // Assert
            using ApplicationDbContext assertContext = this.testDb.CreateDbContext();
            int messagesAfter = await assertContext.Messages.CountAsync();
            Message message = await assertContext.Messages.FindAsync(messageId);

            Assert.That(message, Is.Not.Null);
            Assert.Multiple(() =>
            {
                Assert.That(messagesAfter, Is.EqualTo(messagesBefore + 1));
                Assert.That(message.Content, Is.EqualTo("Hello from the test!"));
                Assert.That(message.ChatRoomId, Is.EqualTo(this.testDb.UniChatRoom.Id));
                Assert.That(message.OwnerId, Is.EqualTo(this.testDb.GuestUser.Id));
            });
        }
    }
}
