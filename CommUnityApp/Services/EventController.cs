using CommUnityApp.ApplicationCore.Interfaces;
using CommUnityApp.ApplicationCore.Models;
using CommUnityApp.Domain.Entities;
using CommUnityApp.InfrastructureLayer.Repositories;
using Dapper;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using QRCoder;
using System.Drawing;
using Microsoft.Data.SqlClient;
using Dapper;
using Microsoft.AspNetCore.Authorization;
using System.Drawing.Imaging;
using static Org.BouncyCastle.Math.EC.ECCurve;
using static System.Runtime.InteropServices.JavaScript.JSType;
using System.Data;

namespace CommUnityApp.Services
{
    [ApiController]
    [Route("api/[controller]")]
    public class EventController : ControllerBase
    {
        private readonly IConfiguration _configuration;

        private readonly IEventRepository _repository;
        private readonly IWebHostEnvironment _env;
        private readonly IUnitOfWork _unitOfWork;
        private readonly IConfiguration _config;

        public EventController(IEventRepository repository, IWebHostEnvironment env, IUnitOfWork unitOfWork, IConfiguration config)
        {
            _repository = repository;
            _env = env;
            _unitOfWork = unitOfWork ?? throw new ArgumentNullException(nameof(unitOfWork));
            _config = config;

        }

        [HttpPost("AddUpdateEvent")]
        public async Task<IActionResult> AddUpdateEvent(
     [FromForm] AddUpdateEventRequest model)
        {
            try
            {
                string imagePath = null;

                if (model.EventImage != null)
                {
                    var folder = Path.Combine(
                        _env.WebRootPath, "Content", "events");

                    Directory.CreateDirectory(folder);

                    var fileName = Guid.NewGuid() +
                        Path.GetExtension(model.EventImage.FileName);

                    var fullPath = Path.Combine(folder, fileName);

                    using var stream = new FileStream(fullPath, FileMode.Create);
                    await model.EventImage.CopyToAsync(stream);

                    imagePath = "/Content/events/" + fileName;
                }

                var result = await _repository
                    .AddUpdateEventAsync(model, imagePath);

                if (result?.ResultId > 0)
                {
                    long eventId = result.ResultId;

                    string registerUrl =
     $"{Request.Scheme}://{Request.Host}/Community/Event/EventDetails?eventId={eventId}";

                    var qrFolder = Path.Combine(
                        _env.WebRootPath,
                        "Content",
                        "eventqr",
                        eventId.ToString());

                    Directory.CreateDirectory(qrFolder);

                    string qrFileName = "event_qr.png";
                    string qrFullPath = Path.Combine(qrFolder, qrFileName);

                    CommUnityApp.ApplicationCore.Models.QRCodeHelper.GenerateQRCode(
                        registerUrl,
                        qrFullPath);

                    string qrDbPath =
                        "/Content/eventqr/" +
                        eventId + "/" + qrFileName;

                    await _repository.UpdateEventQRCodeAsync(
                        eventId,
                        qrDbPath);
                }

                return Ok(result);
            }
            catch (Exception ex)
            {
                return StatusCode(500, ex.Message);
            }
        }

        public static string GenerateQRCode(
        string qrText,
        string folderPath,
        string fileName)
        {
            if (!Directory.Exists(folderPath))
            {
                Directory.CreateDirectory(folderPath);
            }

            string fullPath = Path.Combine(folderPath, fileName);

            QRCodeGenerator generator = new QRCodeGenerator();
            QRCodeData data = generator.CreateQrCode(
                qrText,
                QRCodeGenerator.ECCLevel.Q);

            QRCode qrCode = new QRCode(data);

            using (Bitmap bitmap = qrCode.GetGraphic(20))
            {
                bitmap.Save(fullPath, ImageFormat.Png);
            }

            return fullPath;
        }

        [HttpGet("GetCategories")]
        public async Task<IActionResult> GetCategories()
        {
            var categories = await _repository.GetCategoriesAsync();
            return Ok(categories);
        }

        [HttpPost("PostEvent")]
        public async Task<IActionResult> PostEvent(
     [FromBody] PostEventModel model)
        {
            var result = await _repository
                .PostEventToCommunityUsers(model);

            return Ok(new
            {
                resultId = result.ResultId,
                resultMessage = result.ResultMessage
            });
        }

        // [HttpPost("PostEvent")]
        // public async Task<IActionResult> PostEventToGroups(
        //    [FromBody] PostEventToGroupsRequest model)
        //{
        //   var result = await _repository.PostEventToGroupsAsync(model);
        //   return Ok(result);
        // }

        [HttpGet("GetByCommunity/{communityId}")]
        public async Task<IActionResult> GetByCommunity(long communityId)
        {
            try
            {
                var events = await _repository.GetEventsByCommunityAsync(communityId);
                return Ok(events);
            }
            catch (Exception ex)
            {
                return StatusCode(500, ex.Message);
            }
        }

        [HttpPost("Register")]
        public async Task<IActionResult> RegisterEvent(
         [FromBody] EventRegistrationRequest model)
        {
            if (!ModelState.IsValid)
                return BadRequest(ModelState);

            return Ok(await _repository.RegisterEventAsync(model));
        }
        [HttpGet("GetEventById")]
        public async Task<IActionResult> GetEventById(int eventId)
        {
            var data = await _repository.GetEventByIdAsync(eventId);
            return Ok(data);
        }
        [HttpGet("GetEventDetails/{eventId}")]
        public async Task<IActionResult> GetEventDetails(int eventId)
        {
            var result = await _repository.GetEventByIdAsync(eventId);
            return Ok(result);
        }


        [HttpGet("GetRegistrationById/{id}")]
        public async Task<IActionResult> GetRegistrationById(long id)
        {
            var registration = await _repository.GetRegistrationByIdAsync(id);

            if (registration == null)
                return NotFound();

            return Ok(registration);
        }

        [HttpGet("GetRegistrationsByEvent/{eventId}")]
        public async Task<IActionResult> GetRegistrationsByEvent(long eventId)
        {
            var registrations = await _repository.GetRegistrationsByEventAsync(eventId);
            return Ok(registrations);
        }

        [HttpPost("BookEvent")]
        public async Task<IActionResult> BookEvent([FromBody] EventBookingRequest request)
        {
            var result = await _repository.BookEventAsync(request);

            if (result.Status == 1)
            {
                return Ok(new
                {
                    status = result.Status,
                    message = result.Message,
                    transactionId = result.TransactionId,  
                    userId = result.UserId
                });
            }

            return BadRequest(new
            {
                status = result.Status,
                message = result.Message
            });
        }
        [HttpGet("GetEventDetails")]
        public async Task<IActionResult> GetEventDetails(Guid userId, int eventId)
        {
            var result = await _repository.GetEventDetailsAsync(userId, eventId);

            if (result == null)
            {
                return NotFound(new
                {
                    status = 0,
                    message = "Event not found"
                });
            }

            var baseUrl = $"{Request.Scheme}://{Request.Host}";

            if (!string.IsNullOrEmpty(result.EventImage))
            {
                result.EventImage = baseUrl + result.EventImage;
            }

            return Ok(new
            {
                status = 1,
                data = result
            });
        }
        
        [HttpGet("GetUserEventBookings")]
        public async Task<IActionResult> GetUserBookings(Guid userId)
        {
            var result = await _repository.GetUserBookingsAsync(userId);

            if (result == null || !result.Any())
            {
                return NotFound(new
                {
                    status = 0,
                    message = "No bookings found"
                });
            }

            var baseUrl = $"{Request.Scheme}://{Request.Host}";

            foreach (var item in result)
            {
                if (!string.IsNullOrEmpty(item.EventImage))
                {
                    item.EventImage = baseUrl + item.EventImage;
                }
            }

            return Ok(new
            {
                status = 1,
                data = result
            });
        }
        [HttpGet("GetEventCheckoutSummaryByTransaction")]
        public async Task<IActionResult> GetEventCheckoutSummaryByTransaction(Guid transactionId)
        {
            var result = await _repository.GetEventCheckoutAsync(transactionId);

            if (result == null || result.Status == 0)
            {
                return NotFound(new
                {
                    status = 0,
                    message = "Invalid TransactionId"
                });
            }

            var baseUrl = $"{Request.Scheme}://{Request.Host}";

            if (!string.IsNullOrEmpty(result.EventImage))
            {
                result.EventImage = baseUrl + result.EventImage;
            }

            return Ok(new
            {
                status = 1,
                data = result
            });
        }

        [HttpPost("AddEventPayment")]
        public async Task<IActionResult> AddEventPayment([FromBody] EventPaymentRequest request)
        {
            var result = await _repository.AddEventPaymentAsync(request);

            if (result.Status == 1)
            {
                return Ok(new
                {
                    status = result.Status,
                    message = result.Message,
                    bookingId = result.BookingId,
                    transactionId = result.TransactionId
                });
            }

            return BadRequest(new
            {
                status = result.Status,
                message = result.Message
            });
        }

        [HttpPost("GetEventCheckoutSummaryByUser")]
        public async Task<IActionResult> GetEventCheckoutSummary(EventCheckoutSummaryRequest model)
        {
            var result = await _repository.GetEventCheckoutSummaryAsync(model);

            if (result == null)
            {
                return NotFound(new
                {
                    status = 0,
                    message = "No booking found"
                });
            }

            return Ok(new
            {
                status = 1,
                data = result
            });
        }
        [HttpPost("AddSponsor")]
        public async Task<IActionResult> AddSponsor([FromForm] EventSponsorModel model)
        {
            try
            {
                var communityId = HttpContext.Session.GetString("CommunityId");

                if (string.IsNullOrEmpty(communityId))
                    return Unauthorized("CommunityId not found in session");

                model.CommunityId = Convert.ToInt32(communityId);

                string logoPath = "";

                if (model.LogoFile != null)
                {
                    string folder = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot/uploads/sponsors");

                    if (!Directory.Exists(folder))
                        Directory.CreateDirectory(folder);

                    string fileName = Guid.NewGuid().ToString() + Path.GetExtension(model.LogoFile.FileName);
                    string filePath = Path.Combine(folder, fileName);

                    using (var stream = new FileStream(filePath, FileMode.Create))
                    {
                        await model.LogoFile.CopyToAsync(stream);
                    }

                    logoPath = "/uploads/sponsors/" + fileName;
                }

                var id = await _repository.AddEventSponsor(model, logoPath);

                return Ok(new { message = "Sponsor Added Successfully", sponsorId = id });
            }
            catch (Exception ex)
            {
                return BadRequest(ex.Message);
            }
        }

        [HttpGet("GetSponsors")]
        public async Task<IActionResult> GetSponsors(int eventId)
        {
            var data = await _repository.GetEventSponsors(eventId);

            string baseUrl = $"{Request.Scheme}://{Request.Host}";

            foreach (var item in data)
            {
                if (!string.IsNullOrEmpty(item.LogoPath))
                    item.LogoPath = baseUrl + item.LogoPath;
            }

            return Ok(data);
        }

        [HttpGet("GetAllEventSponsors")]
        public async Task<IActionResult> GetAllSponsors()
        {
            var data = await _repository.GetAllSponsors();

            string baseUrl = $"{Request.Scheme}://{Request.Host}";

            foreach (var item in data)
            {
                if (!string.IsNullOrEmpty(item.LogoPath))
                    item.LogoPath = baseUrl + item.LogoPath;
                else
                    item.LogoPath = baseUrl + "/images/noimage.png";
            }

            return Ok(data);
        }
        [HttpGet("GetSponsorsByCommunity")]
        public async Task<IActionResult> GetSponsorsByCommunity([FromQuery] int? communityId)
        {
            try
            {
                var sessionCommunityId = HttpContext.Session.GetString("CommunityId");

                if (!communityId.HasValue && !string.IsNullOrEmpty(sessionCommunityId))
                    communityId = Convert.ToInt32(sessionCommunityId);

                if (!communityId.HasValue || communityId.Value <= 0)
                    return Unauthorized("Community not logged in");

                var sponsors = await _repository.GetSponsorsByCommunity(communityId.Value);

                return Ok(sponsors);
            }
            catch (Exception ex)
            {
                return StatusCode(500, ex.Message);
            }
        }
        [HttpPost("AttachSponsorToEvent")]
        public async Task<IActionResult> AttachSponsorToEvent([FromBody] EventSponsorMappingModel model)
        {
            try
            {
                if (model.EventId == 0 || model.SponsorId == 0)
                    return BadRequest("Invalid data");

                await _repository.AttachSponsorToEvent(model);

                return Ok("Sponsor linked successfully");
            } 
            catch (Exception ex)
            {
                return BadRequest(ex.Message);
            }
        }
        [HttpGet("GetEventsByCommunity")]
        public async Task<IActionResult> GetEventsByCommunity(int communityId)
        {
            var events = await _repository.GetEventsByCommunity(communityId);
            return Ok(events);
        }
        [HttpGet("GetEventDetailsWithSponsors")]
        public async Task<IActionResult> GetEventDetailsWithSponsors(int eventId)
        {
            var data = await _repository.GetEventDetailsWithSponsors(eventId);

            var baseUrl = $"{Request.Scheme}://{Request.Host}";

            if (!string.IsNullOrWhiteSpace(data.EventImage))
            {
                data.EventImage = $"{baseUrl}/{data.EventImage.TrimStart('/')}";
            }

            foreach (var s in data.Sponsors)
            {
                if (!string.IsNullOrWhiteSpace(s.LogoPath))
                {
                    s.LogoPath = $"{baseUrl}/{s.LogoPath.TrimStart('/')}";
                }
            }

            return Ok(data);
        }

        [HttpGet("GetSponsorsByEvent")]
        public async Task<IActionResult> GetSponsorsByEvent(int eventId)
        {
            try
            {
                var data = await _repository.GetSponsorsByEvent(eventId);
                return Ok(data);
            }
            catch (Exception ex)
            {
                return BadRequest(ex.Message);
            }
        }

        [HttpGet("Get_AllEvents")]
        public async Task<IActionResult> GetAllEvents()
        {
            var data = await _unitOfWork.Events.GetEvents();
            return Ok(data);
        }

        [HttpGet("Get_Top5Events")]
        public async Task<IActionResult> GetTopEvents()
        {
            var data = await _unitOfWork.Events.GetTop5Events();
            return Ok(data);
        }

        [HttpGet("Get_EventDetails")]
        public async Task<IActionResult> GetEventsById(int EventId)
        {
            var data = await _unitOfWork.Events.GetEventById(EventId);
            return Ok(data);
        }

            [HttpGet("GetUsersByCommunityId")]
            public async Task<IActionResult> GetUsersByCommunityId(int communityId)
            {
                var result = await _unitOfWork.Events
                    .GetUsersByCommunityId(communityId);

                return Ok(new
                {
                    Status = true,
                    Data = result
                });
            }

         

            [HttpPost("PostEventToCommunityUsers")]
            public async Task<IActionResult> PostEventToCommunityUsers(
                [FromBody] PostEventModel model)
            {
                var result = await _unitOfWork.Events
                    .PostEventToCommunityUsers(model);

                return Ok(new
                {
                    ResultId = result.ResultId,
                    ResultMessage = result.ResultMessage
                });
            }
        [HttpGet("GetPostedEventsByUser")]
        public async Task<IActionResult> GetPostedEventsByUser(Guid userId)
        {
            var result = await _unitOfWork.Events
                .GetPostedEventsByUser(userId);

            return Ok(new
            {
                Status = true,
                Data = result
            });
        }

        [HttpPost("AddBookEvent")]
        public async Task<IActionResult> AddBookEvent(BookEventRequest model)
        {
            var result = await _repository.AddBookEvent(model);

            return Ok(result);
        }



        [HttpGet("GetUserTicketDetails")]
        public async Task<IActionResult> GetUserTicketDetails(int ticketId)
        {
            var result = await _repository.GetUserTicketDetails(ticketId);

            if (result == null)
            {
                return NotFound();
            }

            var baseUrl = $"{Request.Scheme}://{Request.Host}";

            if (result.TicketDetails != null &&
                !string.IsNullOrEmpty(result.TicketDetails.EventImage))
            {
                result.TicketDetails.EventImage =
                    $"{baseUrl}{result.TicketDetails.EventImage}";
            }

            if (result.TicketDetails != null &&
                !string.IsNullOrEmpty(result.TicketDetails.QRCodePath))
            {
                result.TicketDetails.QRCodePath =
                    $"{baseUrl}{result.TicketDetails.QRCodePath}";
            }

            if (result.Sponsors != null && result.Sponsors.Any())
            {
                foreach (var s in result.Sponsors)
                {
                    if (!string.IsNullOrEmpty(s.LogoPath))
                    {
                        s.LogoPath =
                            $"{baseUrl}/uploads/sponsors/{s.LogoPath}";
                    }
                }
            }

            return Ok(result);
        }

        [HttpGet("GetSponsorDetailsById")]
        public async Task<IActionResult> GetSponsorDetailsById(int sponsorId)
        {
            var result = await _repository.GetSponsorDetailsById(sponsorId);

            if (result?.SponsorDetails != null)
            {
                var baseUrl = $"{Request.Scheme}://{Request.Host}";

                if (!string.IsNullOrEmpty(result.SponsorDetails.LogoPath))
                {
                    result.SponsorDetails.LogoPath =
                        $"{baseUrl}/uploads/sponsors/{result.SponsorDetails.LogoPath}";
                }
            }

            return Ok(result);
        }

        [HttpGet("GetBookedTicketsByUserId")]
        public async Task<IActionResult> GetBookedTicketsByUserId(Guid userId)
        {
            var result = await _repository
                .GetBookedTicketsByUserId(userId);

            return Ok(result);
        }

        [HttpGet("CheckInTicket")]
        public async Task<IActionResult> CheckInTicket(string ticketCode)
        {
            var result = await _repository.CheckInTicket(ticketCode);

            return Ok(result);
        }

        [HttpGet("GetTicketTypesByEventId")]
        public async Task<IActionResult> GetTicketTypesByEventId(int eventId)
        {
            var result = await _repository.GetTicketTypesByEventId(eventId);

            return Ok(new
            {
                Status = 1,
                TicketTypes = result
            });
        }

        [HttpPost("AddEventTicketType")]
        public async Task<IActionResult> AddEventTicketType([FromBody] AddEventTicketTypeModel model)
        {
            var result = await _repository.AddEventTicketType(model);
            return Ok(result);
        }

        [HttpGet("GetEventsDropdown")]
        public async Task<IActionResult> GetEventsDropdown([FromQuery] long communityId)
        {
            if (communityId <= 0)
                return BadRequest("Valid CommunityId is required.");

            var result = await _repository.GetEventsDropdown(communityId);

            return Ok(result);
        }
        [HttpGet("GetEventTicketTypes")]
        public async Task<IActionResult> GetEventTicketTypes()
        {
            var result = await _repository.GetEventTicketTypes();

            return Ok(result);
        }
        [HttpDelete("DeleteEventTicketType")]
        public async Task<IActionResult> DeleteEventTicketType(int ticketTypeId)
        {
            var result = await _repository.DeleteEventTicketType(ticketTypeId);

            return Ok(result);
        }

        [HttpGet("GetTopFivePostedEventsByUser")]
        public async Task<IActionResult> GetTopFivePostedEventsByUser(Guid userId)
        {
            var data = await _unitOfWork.Events
                .GetTopFivePostedEventsByUser(userId);

            return Ok(new
            {
                ResultId = 1,
                ResultMessage = "Success",
                Status = true,
                Data = data
            });
        }


        [HttpGet("GetEventTicketBookings")]
        public async Task<IActionResult> GetEventTicketBookings(int eventId)
        {
            var data = await _unitOfWork.Events.GetEventTicketBookings(eventId);

            return Ok(new
            {
                ResultId = 1,
                ResultMessage = "Success",
                Status = true,
                Data = data
            });
        }



 
            [HttpPost("CreateEventShare")]
            public async Task<IActionResult> CreateEventShare([FromBody] CreateEventShareRequest request)
            {
                if (request == null)
                {
                    return BadRequest(new
                    {
                        resultId = 0,
                        resultMessage = "Invalid request."
                    });
                }

                if (request.EventId <= 0)
                {
                    return BadRequest(new
                    {
                        resultId = 0,
                        resultMessage = "Valid EventId is required."
                    });
                }

                if (request.UserId == Guid.Empty)
                {
                    return BadRequest(new
                    {
                        resultId = 0,
                        resultMessage = "Valid UserId is required."
                    });
                }

                try
                {
                    var result =
                        await _repository.CreateEventShare(request);

                    if (result == null ||
                        result.ResultId == 0)
                    {
                        return BadRequest(new
                        {
                            resultId = 0,
                            resultMessage =
                                result?.ResultMessage ??
                                "Unable to create event share."
                        });
                    }

                    string shareUrl = 
                        $"https://indocommunity.com/share/event/{request.EventId}?ref={result.ShareToken}";

                    return Ok(new
                    { 
                        resultId = 1,

                        resultMessage =
                            "Event share link created successfully.",

                        shareId = result.ShareId,

                        shareToken = result.ShareToken,

                        eventId = result.EventId,

                        shareUrl = shareUrl
                    });
                }
                catch (Exception ex)
                {
                    return StatusCode(500, new
                    {
                        resultId = 0,
                        resultMessage =
                            "An error occurred while creating event share.",
                        error = ex.Message
                    });
                }
            }

        [HttpPost("RegisterEventShareReceiver")]
        public async Task<IActionResult> RegisterEventShareReceiver([FromBody] RegisterEventShareReceiverRequest request)
        {
            if (request == null)
            {
                return BadRequest(new
                {
                    resultId = 0,
                    resultMessage = "Invalid request."
                });
            }

            if (request.ShareToken == Guid.Empty)
            {
                return BadRequest(new
                {
                    resultId = 0,
                    resultMessage = "Valid ShareToken is required."
                });
            }

            if (request.UserId == Guid.Empty)
            {
                return BadRequest(new
                {
                    resultId = 0,
                    resultMessage = "Valid UserId is required."
                });
            }

            try
            {
                var result =
                    await _repository.RegisterEventShareReceiver(request);

                if (result == null || result.ResultId == 0)
                {
                    return BadRequest(new
                    {
                        resultId = 0,
                        resultMessage =
                            result?.ResultMessage ??
                            "Unable to register event share receiver."
                    });
                }

                return Ok(new
                {
                    resultId = 1,
                    resultMessage =
                        result.ResultMessage ??
                        "Event share receiver registered successfully.",

                    shareId = result.ShareId,
                    eventId = result.EventId,
                    userId = request.UserId
                });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new
                {
                    resultId = 0,
                    resultMessage =
                        "An error occurred while registering event share receiver.",
                    error = ex.Message
                });
            } 
        }


        [HttpGet("GetEventByShareToken")] 
        public async Task<IActionResult> GetEventByShareToken([FromQuery] Guid shareToken)
        {
            if (shareToken == Guid.Empty)
            {
                return BadRequest(new
                {
                    resultId = 0,
                    resultMessage = "Invalid share token."
                });
            } 

            try
            {
                var share =
                    await _repository.GetEventShare(shareToken);

                if (share == null)
                {
                    return NotFound(new
                    {
                        resultId = 0,
                        resultMessage =
                            "Event share link is invalid or expired."
                    });
                }

                return Ok(new
                {
                    resultId = 1,
                    resultMessage =
                        "Event share details retrieved successfully.",

                    shareId = share.ShareId,
                    shareToken = share.ShareToken,

                    eventId = share.EventId,

                    eventName = share.EventName,
                    eventImage = share.EventImage,
                    description = share.Description,
                    location = share.Location,

                    startDate = share.StartDate,
                    endDate = share.EndDate,

                    friendRewardCoins = share.FriendRewardCoins
                });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new
                {
                    resultId = 0,
                    resultMessage =
                        "Unable to load shared event.",
                    error = ex.Message
                });
            }
        }


        [HttpGet("GetCommunityEventsById")]
        public async Task<IActionResult> GetCommunityEventsAsync(int communityId)
        {
            var events = await _repository.GetCommunityEventsAsync(communityId);
            return Ok(events);
        }
    }
    }

