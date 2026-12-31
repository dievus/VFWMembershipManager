using System.Security.Claims;
using MembershipManager.Data;
using MembershipManager.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace MembershipManager.Web;

internal static class WebApi
{
    public static void Map(WebApplication app, AppServices services)
    {
        var api = app.MapGroup("/api");
        api.MapPost("/auth/login", (LoginRequest request, HttpContext http) => Login(services, request, http)).AllowAnonymous();
        api.MapPost("/auth/logout", async (HttpContext http) =>
        {
            var user = CurrentUser(http, services);
            if (user is not null)
            {
                ActivityActor.User = user;
                services.Activity.Write("Signed out", $"{user.DisplayName} signed out of the web UI.");
            }

            await http.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            ActivityActor.User = null;
            return Results.Ok(new { ok = true });
        }).AllowAnonymous();

        var authed = api.MapGroup("").RequireAuthorization();
        authed.AddEndpointFilter(async (context, next) =>
        {
            var user = CurrentUser(context.HttpContext, services);
            ActivityActor.User = user;
            try
            {
                if (user is not null && user.IsStaff && !StaffAllowed(context.HttpContext.Request))
                {
                    return Results.Json(
                        new { error = "Staff accounts can only look up, add, update, or renew members." },
                        statusCode: StatusCodes.Status403Forbidden);
                }

                if (user is not null && user.IsCanteenManager && !CanteenAllowed(context.HttpContext.Request))
                {
                    return Results.Json(
                        new { error = "Canteen Manager accounts can only use inventory and inventory activity." },
                        statusCode: StatusCodes.Status403Forbidden);
                }

                if (user is not null &&
                    IsInventoryRequest(context.HttpContext.Request) &&
                    (!user.CanManageInventory || !services.Plugins.IsEnabled(PluginRegistry.InventoryId)))
                {
                    return Results.Json(
                        new { error = "That plugin is turned off or not available for this account." },
                        statusCode: StatusCodes.Status403Forbidden);
                }

                return await next(context);
            }
            finally
            {
                ActivityActor.User = null;
            }
        });
        authed.MapGet("/auth/me", (HttpContext http) =>
        {
            var user = CurrentUser(http, services);
            return user is null
                ? Results.Unauthorized()
                : Results.Ok(OfficerDto(user, services));
        });

        authed.MapGet("/dashboard", () => Results.Ok(services.Reports.GetDashboard()));
        authed.MapGet("/activity", (HttpContext http) =>
        {
            var user = CurrentUser(http, services);
            var logs = services.Activity.Recent()
                .Where(log => ActivityVisibility.VisibleTo(user, log))
                .ToList();

            return Results.Ok(logs.Select(ActivityDto));
        });

        authed.MapGet("/members", (string? q, string? type, string? status, string? paid, HttpContext http) =>
        {
            MembershipType? parsedType = MembershipLabels.TryParseType(type, out var t) && type is not "All types" and not null and not ""
                ? t
                : null;
            MemberStatus? parsedStatus = MembershipLabels.TryParseStatus(status, out var s) && status is not "All statuses" and not null and not ""
                ? s
                : null;
            bool? parsedPaid = paid switch
            {
                "Paid" or "true" => true,
                "Unpaid" or "false" => false,
                _ => null
            };
            var user = CurrentUser(http, services);
            if (user?.IsStaff == true)
            {
                if (string.IsNullOrWhiteSpace(q))
                {
                    return Results.Ok(Array.Empty<object>());
                }

                return Results.Ok(services.Members.Search(q, null, null, null).Select(StaffSearchCard));
            }

            return Results.Ok(services.Members.Search(q, parsedType, parsedStatus, parsedPaid));
        });

        authed.MapGet("/members/sponsors", (string? excludeId, string? includeId) =>
            Results.Ok(services.Members.GetEligibleSponsors(ParseOptionalId(excludeId), ParseOptionalId(includeId))));

        authed.MapGet("/members/{id:int}", (int id, HttpContext http) =>
        {
            var member = services.Members.Get(id);
            if (member is null)
            {
                return Results.NotFound(new { error = "That member was not found." });
            }

            var user = CurrentUser(http, services);
            return Results.Ok(user?.IsStaff == true ? StaffMemberCard(services, member) : MemberDetail(services, member));
        });

        authed.MapPost("/members", (MemberSaveRequest request, HttpContext http) =>
            SaveMember(services, http, request, 0));
        authed.MapPut("/members/{id:int}", (int id, MemberSaveRequest request, HttpContext http) =>
            SaveMember(services, http, request, id));
        authed.MapDelete("/members/{id:int}", (int id) => Run(() =>
        {
            services.Members.Delete(id);
            return Results.Ok(new { ok = true });
        }));

        authed.MapGet("/members/{id:int}/payments", (int id) =>
            Results.Ok(services.Members.GetPayments(id).Select(PaymentDto)));
        authed.MapGet("/members/{id:int}/quote", (int id, DateTime? date) =>
            Run(() => Results.Ok(services.Payments.QuoteFor(id, date ?? DateTime.Today))));
        authed.MapGet("/payments/quote-new", (string type, DateTime? date, bool life = false) => Run(() =>
        {
            if (!MembershipLabels.TryParseType(type, out var parsed))
            {
                throw new InvalidOperationException("Choose a membership type.");
            }

            var quote = life && MembershipRules.AllowsLifeMembership(parsed)
                ? DuesCalculator.Quote(parsed, date ?? DateTime.Today, 0, null, isLifeMember: true)
                : services.Payments.QuoteForNew(parsed, date ?? DateTime.Today);
            return Results.Ok(quote);
        }));
        authed.MapPost("/members/{id:int}/payments", (int id, PaymentSaveRequest request, HttpContext http) => Run(() =>
        {
            if (!MembershipLabels.TryParseMethod(request.Method, out var method) &&
                !Enum.TryParse(request.Method, true, out method))
            {
                throw new InvalidOperationException("Choose a payment method.");
            }

            var user = CurrentUser(http, services);
            var member = services.Members.Get(id) ?? throw new InvalidOperationException("That member was not found.");
            if (user?.IsStaff == true)
            {
                if (member.IsLifeMember)
                {
                    throw new InvalidOperationException("Life members do not renew.");
                }

                if (member.Status is MemberStatus.Deceased or MemberStatus.Transferred)
                {
                    throw new InvalidOperationException("This membership cannot be renewed from the kiosk.");
                }
            }

            var payment = services.Payments.Record(
                id,
                request.PaymentDate,
                request.Amount,
                method,
                request.PeriodStart,
                request.PeriodEnd,
                request.Notes,
                user?.DisplayName);
            return Results.Ok(PaymentDto(payment));
        }));

        authed.MapGet("/members/{id:int}/applications", (int id) =>
            Results.Ok(services.Applications.List(id).Select(ApplicationDto)));
        authed.MapPost("/members/{id:int}/applications", async (int id, HttpRequest request, HttpContext http) =>
        {
            return await RunAsync(async () =>
            {
                if (!request.HasFormContentType)
                {
                    throw new InvalidOperationException("Attach an application file.");
                }

                var form = await request.ReadFormAsync();
                var saved = new List<string>();
                try
                {
                    foreach (var file in form.Files)
                    {
                        saved.Add(await SaveUpload(file));
                    }

                    if (saved.Count == 0)
                    {
                        throw new InvalidOperationException("Attach an application file.");
                    }

                    var user = CurrentUser(http, services);
                    services.Applications.SaveChanges(id, saved, Array.Empty<int>(), user?.DisplayName);
                    return Results.Ok(services.Applications.List(id).Select(ApplicationDto));
                }
                finally
                {
                    foreach (var path in saved)
                    {
                        TryDelete(path);
                    }
                }
            });
        }).DisableAntiforgery();
        authed.MapGet("/members/{id:int}/applications/{documentId:int}", (int id, int documentId) =>
        {
            var document = services.Applications.List(id).FirstOrDefault(d => d.Id == documentId);
            if (document is null || !File.Exists(document.StoredPath))
            {
                return Results.NotFound(new { error = "That application file is no longer on this computer." });
            }

            return Results.File(document.StoredPath, ContentType(document.OriginalFileName), document.OriginalFileName);
        });
        authed.MapDelete("/members/{id:int}/applications/{documentId:int}", (int id, int documentId, HttpContext http) => Run(() =>
        {
            var user = CurrentUser(http, services);
            services.Applications.SaveChanges(id, Array.Empty<string>(), new[] { documentId }, user?.DisplayName);
            return Results.Ok(services.Applications.List(id).Select(ApplicationDto));
        }));

        authed.MapGet("/reports/{key}", (string key, string? q, string? type, string? status, string? paid) =>
            Results.Ok(services.Reports.Build(key, ReportFilter.FromLabels(q, type, status, paid))));
        authed.MapGet("/reports/{key}/export", (string key, string format, string? q, string? type, string? status, string? paid) =>
        {
            var table = services.Reports.Build(key, ReportFilter.FromLabels(q, type, status, paid));
            var excel = string.Equals(format, "xlsx", StringComparison.OrdinalIgnoreCase);
            var path = TempFile(excel ? ".xlsx" : ".csv");
            services.ImportExport.ExportReport(path, table, excel);
            return Download(path, $"{SafeName(table.Title)}.{(excel ? "xlsx" : "csv")}");
        });

        authed.MapGet("/export/members", (string format) => ExportFile(services, "members", format));
        authed.MapGet("/export/payments", (string format) => ExportFile(services, "payments", format));
        authed.MapGet("/export/member-template", (string format) => TemplateFile(services, "members", format));
        authed.MapGet("/export/payment-template", (string format) => TemplateFile(services, "payments", format));
        authed.MapPost("/import/members", async (HttpRequest request) => await ImportFile(request, path => services.ImportExport.ImportMembers(path))).DisableAntiforgery();
        authed.MapPost("/import/payments", async (HttpRequest request) => await ImportFile(request, path => services.ImportExport.ImportPayments(path))).DisableAntiforgery();
        authed.MapGet("/backup", () =>
        {
            var path = TempFile(".db");
            services.Backup.Backup(path);
            return Download(path, $"membership-backup-{DateTime.Today:yyyyMMdd}.db");
        });
        authed.MapPost("/restore", async (HttpRequest request) =>
        {
            return await RunAsync(async () =>
            {
                var path = await SaveFormFile(request, ".db");
                try
                {
                    services.Backup.Restore(path);
                    return Results.Ok(new { ok = true, message = "The backup was restored." });
                }
                finally
                {
                    TryDelete(path);
                }
            });
        }).DisableAntiforgery();

        MapInventory(authed, services);
        authed.MapGet("/updates", async () =>
        {
            AppUpdate? update = null;
            string? error = null;
            try
            {
                update = await services.Updates.CheckAsync();
            }
            catch (Exception ex)
            {
                error = ex.Message;
            }

            return Results.Ok(new
            {
                currentVersion = services.Updates.CurrentVersion.ToString(),
                available = update?.IsNewer == true,
                version = update?.Version.ToString(),
                notes = update?.Notes,
                asset = update?.AssetName,
                error
            });
        });
        authed.MapPost("/updates/install", async (HttpContext http) =>
        {
            var user = CurrentUser(http, services);
            if (user?.IsOfficer != true)
            {
                return Results.Json(new { error = "Only an officer can install an update." }, statusCode: StatusCodes.Status403Forbidden);
            }

            var update = await services.Updates.CheckAsync();
            if (update is null || !update.IsNewer)
            {
                return Results.Ok(new { installed = false, message = "No newer release was found." });
            }

            await services.Updates.DownloadAndApplyAsync(update);
            http.Response.OnCompleted(() =>
            {
                services.Web.Stop();
                Environment.Exit(0);
                return Task.CompletedTask;
            });
            return Results.Ok(new { installed = true, message = $"Installing version {update.Version}." });
        });
        authed.MapGet("/settings", () => Results.Ok(SettingsDto(services)));
        authed.MapPut("/settings/plugins", (PluginSaveRequest request) => Run(() =>
        {
            foreach (var plugin in request.Plugins ?? Array.Empty<PluginToggleRequest>())
            {
                services.Plugins.SetEnabled(plugin.Id ?? string.Empty, plugin.Enabled);
            }

            return Results.Ok(SettingsDto(services));
        }));
        authed.MapPut("/settings", (SettingsSaveRequest request) => Run(() =>
        {
            services.Settings.SetPostName(request.PostName);
            services.Settings.SetRates(new Dictionary<MembershipType, decimal>
            {
                [MembershipType.VfwPost] = request.PostRate,
                [MembershipType.VfwAuxiliary] = request.AuxiliaryRate,
                [MembershipType.Associate] = request.AssociateRate,
                [MembershipType.Social] = request.SocialRate
            });
            var types = new HashSet<MembershipType>();
            foreach (var name in request.ProrationTypes ?? Array.Empty<string>())
            {
                if (MembershipLabels.TryParseType(name, out var type))
                {
                    types.Add(type);
                }
            }

            if (!Enum.TryParse(request.ChargeMode, true, out ProrationChargeMode mode))
            {
                throw new InvalidOperationException("Choose how proration is charged.");
            }

            services.Settings.SetProration(new ProrationRules(
                request.ProrationEnabled,
                request.CutoffMonth,
                request.CutoffDay,
                mode,
                request.ProrationPercent,
                request.ProrationFixedAmount,
                types));
            services.Settings.SetSponsorship(new SponsorshipRules(new Dictionary<MembershipType, int?>
            {
                [MembershipType.VfwPost] = SponsorshipRules.ParseLimit(request.SponsorLimitPost),
                [MembershipType.VfwAuxiliary] = SponsorshipRules.ParseLimit(request.SponsorLimitAuxiliary),
                [MembershipType.Associate] = SponsorshipRules.ParseLimit(request.SponsorLimitAssociate),
                [MembershipType.Social] = SponsorshipRules.ParseLimit(request.SponsorLimitSocial)
            }));
            return Results.Ok(SettingsDto(services));
        }));
        authed.MapPut("/settings/network", (NetworkSaveRequest request, HttpContext http) => Run(() =>
        {
            var settings = new NetworkSettings
            {
                WebUiEnabled = request.WebUiEnabled,
                ApiEnabled = request.ApiEnabled,
                LocalNetwork = string.Equals(request.AccessMode, NetworkSettings.NetworkMode, StringComparison.OrdinalIgnoreCase),
                Port = request.Port
            };
            services.Settings.SetNetwork(settings);
            http.Response.OnCompleted(() =>
            {
                services.Web.ApplySoon();
                return Task.CompletedTask;
            });
            return Results.Ok(SettingsDto(services));
        }));
        authed.MapGet("/officers", () => Results.Ok(services.Auth.ListUsers().Select(OfficerAccountDto)));
        authed.MapPost("/officers", (OfficerSaveRequest request) => Run(() =>
        {
            var role = MembershipLabels.TryParseRole(request.Role, out var parsed) ? parsed : AccountRole.Officer;
            services.Auth.Register(request.DisplayName, request.Username, request.Password, role);
            return Results.Ok(services.Auth.ListUsers().Select(OfficerAccountDto));
        }));
        authed.MapDelete("/officers/{id:int}", (int id, HttpContext http) => Run(() =>
        {
            var user = CurrentUser(http, services) ?? throw new InvalidOperationException("Sign in to continue.");
            services.Auth.RemoveUser(id, user.Id);
            return Results.Ok(services.Auth.ListUsers().Select(OfficerAccountDto));
        }));
        authed.MapPost("/auth/password", (PasswordChangeRequest request, HttpContext http) => Run(() =>
        {
            var user = CurrentUser(http, services) ?? throw new InvalidOperationException("Sign in to continue.");
            services.Auth.ChangePassword(user.Id, request.CurrentPassword, request.NewPassword);
            return Results.Ok(new { ok = true });
        }));
        authed.MapGet("/lookups", () => Results.Ok(new
        {
            types = Enum.GetValues<MembershipType>().Select(t => new { value = t.ToString(), label = MembershipLabels.TypeName(t) }),
            statuses = Enum.GetValues<MemberStatus>().Select(s => new { value = s.ToString(), label = MembershipLabels.StatusName(s) }),
            methods = Enum.GetValues<PaymentMethod>().Select(m => new { value = m.ToString(), label = MembershipLabels.MethodName(m) }),
            roles = Enum.GetValues<AccountRole>().Select(r => new { value = r.ToString(), label = MembershipLabels.RoleName(r) }),
            inventoryCategories = Enum.GetValues<InventoryCategory>().Select(c => new { value = c.ToString(), label = MembershipLabels.CategoryName(c) }),
            inventoryUnits = Enum.GetValues<InventoryUnit>().Select(u => new { value = u.ToString(), label = MembershipLabels.UnitName(u) }),
            reports = new[]
            {
                new { value = "roster", label = "Member roster" },
                new { value = "counts", label = "Counts by type and status" },
                new { value = "paid", label = "Paid dues" },
                new { value = "unpaid", label = "Unpaid dues" },
                new { value = "expiring", label = "Expiring within 60 days" }
            }
        }));
    }

    private static async Task<IResult> Login(AppServices services, LoginRequest request, HttpContext http)
    {
        var user = services.Auth.Login(request.Username ?? string.Empty, request.Password ?? string.Empty);
        if (user is null)
        {
            return Results.Json(new { error = "The username or password is incorrect." }, statusCode: StatusCodes.Status401Unauthorized);
        }

        var claims = new[]
        {
            new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new Claim(ClaimTypes.Name, user.DisplayName),
            new Claim(ClaimTypes.Role, user.Role.ToString()),
            new Claim("username", user.Username)
        };
        await http.SignInAsync(
            CookieAuthenticationDefaults.AuthenticationScheme,
            new ClaimsPrincipal(new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme)));
        ActivityActor.User = user;
        services.Activity.Write("Signed in", $"{user.DisplayName} signed in on the web UI.");
        ActivityActor.User = null;
        return Results.Ok(OfficerDto(user, services));
    }

    private static IResult SaveMember(AppServices services, HttpContext http, MemberSaveRequest request, int id) => Run(() =>
    {
        var user = CurrentUser(http, services);
        if (user?.IsStaff == true && id != 0)
        {
            return SaveStaffMemberUpdate(services, request, id, user.DisplayName);
        }

        if (!MembershipLabels.TryParseType(request.Type, out var type) && !Enum.TryParse(request.Type, true, out type))
        {
            throw new InvalidOperationException("Choose a membership type.");
        }

        if (!MembershipLabels.TryParseStatus(request.Status, out var status) && !Enum.TryParse(request.Status, true, out status))
        {
            throw new InvalidOperationException("Choose a membership status.");
        }

        if (!MembershipLabels.TryParseMethod(request.OpeningMethod, out var method) &&
            !Enum.TryParse(request.OpeningMethod, true, out method))
        {
            method = PaymentMethod.Cash;
        }

        if (user?.IsStaff == true)
        {
            status = MemberStatus.Active;
            request = request with
            {
                Status = MemberStatus.Active.ToString(),
                IsLifeMember = false,
                IsGrandfathered = false,
                Notes = null,
                RecordOpeningPayment = true
            };
        }

        var saved = services.Members.Save(
            new Member
            {
                Id = id,
                FirstName = request.FirstName ?? string.Empty,
                LastName = request.LastName ?? string.Empty,
                Type = type,
                Status = status,
                JoinDate = request.JoinDate == default ? DateTime.Today : request.JoinDate,
                PeriodStart = request.PeriodStart,
                PeriodEnd = request.PeriodEnd,
                NationalMemberNumber = request.NationalMemberNumber,
                StreetAddress = request.StreetAddress,
                City = request.City,
                State = request.State,
                PostalCode = request.PostalCode,
                Phone = request.Phone,
                Email = request.Email,
                DateOfBirth = request.DateOfBirth,
                BranchOfService = request.BranchOfService,
                SponsorId = request.SponsorId,
                IsLifeMember = request.IsLifeMember,
                IsGrandfathered = request.IsGrandfathered,
                Notes = request.Notes
            },
            id == 0 && request.RecordOpeningPayment,
            request.OpeningAmount,
            method,
            user?.DisplayName);
        var loaded = services.Members.Get(saved.Id)!;
        return Results.Ok(user?.IsStaff == true ? StaffMemberCard(services, loaded) : MemberDetail(services, loaded));
    });

    private static object MemberDetail(AppServices services, Member member) => new
    {
        member.Id,
        member.LocalMemberNumber,
        member.FirstName,
        member.LastName,
        type = member.Type.ToString(),
        typeName = MembershipLabels.TypeName(member.Type),
        status = member.Status.ToString(),
        statusName = MembershipLabels.StatusName(member.Status),
        joinDate = member.JoinDate,
        periodStart = member.PeriodStart,
        periodEnd = member.PeriodEnd,
        member.NationalMemberNumber,
        member.StreetAddress,
        member.City,
        member.State,
        member.PostalCode,
        member.Phone,
        member.Email,
        dateOfBirth = member.DateOfBirth,
        member.BranchOfService,
        member.SponsorId,
        sponsorName = member.Sponsor?.FullName,
        member.IsLifeMember,
        member.IsGrandfathered,
        member.Notes,
        payments = services.Members.GetPayments(member.Id).Select(PaymentDto),
        applications = services.Applications.List(member.Id).Select(ApplicationDto)
    };

    private static object PaymentDto(Payment payment) => new
    {
        payment.Id,
        payment.MemberId,
        paymentDate = payment.PaymentDate,
        payment.Amount,
        method = payment.Method.ToString(),
        methodName = MembershipLabels.MethodName(payment.Method),
        periodStart = payment.PeriodStart,
        periodEnd = payment.PeriodEnd,
        payment.Notes,
        payment.RecordedBy
    };

    private static object ApplicationDto(ApplicationDocumentInfo document) => new
    {
        document.Id,
        document.OriginalFileName,
        uploadedAt = document.UploadedAt
    };

    private static object ActivityDto(ActivityLog log) => new
    {
        log.Id,
        log.OccurredAt,
        log.DisplayName,
        log.Username,
        log.Action,
        log.Details,
        log.MemberId
    };

    private static object OfficerDto(UserAccount user, AppServices services) => new
    {
        user.Id,
        user.DisplayName,
        user.Username,
        role = user.Role.ToString(),
        roleName = user.RoleName,
        isStaff = user.IsStaff,
        isOfficer = user.IsOfficer,
        isCanteenManager = user.IsCanteenManager,
        canManageInventory = user.CanManageInventory && services.Plugins.IsEnabled(PluginRegistry.InventoryId),
        inventoryEnabled = services.Plugins.IsEnabled(PluginRegistry.InventoryId),
        plugins = services.Plugins.ListFor(user).Select(plugin => new { plugin.Id, plugin.Name, plugin.NavLabel, plugin.WebPageId, plugin.Enabled }),
        postName = services.Settings.GetPostName(),
        version = services.Updates.CurrentVersion.ToString(3)
    };

    private static object OfficerAccountDto(UserAccount user) => new
    {
        user.Id,
        user.DisplayName,
        user.Username,
        role = user.Role.ToString(),
        roleName = user.RoleName
    };

    private static object StaffMemberCard(AppServices services, Member member)
    {
        var today = DateTime.Today;
        var paid = MembershipRules.IsPaidThrough(member, today);
        return new
        {
            member.Id,
            member.LocalMemberNumber,
            member.FirstName,
            member.LastName,
            type = member.Type.ToString(),
            typeName = MembershipLabels.TypeName(member.Type),
            membershipTypeName = MembershipLabels.TypeName(member.Type),
            status = member.Status.ToString(),
            statusName = MembershipLabels.StatusName(member.Status),
            paidLabel = member.IsLifeMember ? "Life" : paid ? "Paid" : "Unpaid",
            isPaid = paid,
            periodEnd = member.IsLifeMember ? MembershipRules.LifePeriodEnd : member.PeriodEnd,
            periodEndLabel = member.IsLifeMember ? "Life" : member.PeriodEnd.ToString("MMM d, yyyy"),
            phone = member.Phone ?? string.Empty,
            email = member.Email ?? string.Empty,
            nationalMemberNumber = member.NationalMemberNumber ?? string.Empty,
            streetAddress = member.StreetAddress ?? string.Empty,
            city = member.City ?? string.Empty,
            state = member.State ?? string.Empty,
            postalCode = member.PostalCode ?? string.Empty,
            dateOfBirth = member.DateOfBirth,
            branchOfService = member.BranchOfService ?? string.Empty,
            sponsorId = member.SponsorId,
            member.IsLifeMember
        };
    }

    private static IResult SaveStaffMemberUpdate(AppServices services, MemberSaveRequest request, int id, string recordedBy)
    {
        var existing = services.Members.Get(id) ?? throw new InvalidOperationException("That member was not found.");
        var saved = services.Members.Save(
            new Member
            {
                Id = existing.Id,
                FirstName = request.FirstName ?? string.Empty,
                LastName = request.LastName ?? string.Empty,
                Type = existing.Type,
                Status = existing.Status,
                JoinDate = existing.JoinDate,
                PeriodStart = existing.PeriodStart,
                PeriodEnd = existing.PeriodEnd,
                NationalMemberNumber = request.NationalMemberNumber,
                StreetAddress = request.StreetAddress,
                City = request.City,
                State = request.State,
                PostalCode = request.PostalCode,
                Phone = request.Phone,
                Email = request.Email,
                DateOfBirth = request.DateOfBirth,
                BranchOfService = request.BranchOfService,
                SponsorId = existing.Type == MembershipType.Social ? request.SponsorId : existing.SponsorId,
                IsLifeMember = existing.IsLifeMember,
                IsGrandfathered = existing.IsGrandfathered,
                Notes = existing.Notes
            },
            false,
            0,
            PaymentMethod.Cash,
            recordedBy);
        var loaded = services.Members.Get(saved.Id)!;
        return Results.Ok(StaffMemberCard(services, loaded));
    }

    private static object StaffSearchCard(MemberListItem row) => new
    {
        row.Id,
        row.LocalMemberNumber,
        row.FirstName,
        row.LastName,
        type = row.Type.ToString(),
        typeName = row.MembershipTypeName,
        membershipTypeName = row.MembershipTypeName,
        status = row.Status.ToString(),
        row.StatusName,
        row.PaidLabel,
        row.IsPaid,
        row.PeriodEnd,
        row.PeriodEndLabel,
        row.Phone,
        row.Email,
        isLifeMember = row.PaidLabel == "Life"
    };

    private static bool StaffAllowed(HttpRequest request)
    {
        var path = request.Path.Value ?? string.Empty;
        var method = request.Method;
        if (path.Equals("/api/auth/me", StringComparison.OrdinalIgnoreCase) && HttpMethods.IsGet(method))
        {
            return true;
        }

        if (path.Equals("/api/auth/password", StringComparison.OrdinalIgnoreCase) && HttpMethods.IsPost(method))
        {
            return true;
        }

        if (path.Equals("/api/lookups", StringComparison.OrdinalIgnoreCase) && HttpMethods.IsGet(method))
        {
            return true;
        }

        if (path.Equals("/api/members", StringComparison.OrdinalIgnoreCase) &&
            (HttpMethods.IsGet(method) || HttpMethods.IsPost(method)))
        {
            return true;
        }

        if (path.Equals("/api/members/sponsors", StringComparison.OrdinalIgnoreCase) && HttpMethods.IsGet(method))
        {
            return true;
        }

        if (path.Equals("/api/payments/quote-new", StringComparison.OrdinalIgnoreCase) && HttpMethods.IsGet(method))
        {
            return true;
        }

        var parts = path.Split('/', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 3 &&
            parts[0].Equals("api", StringComparison.OrdinalIgnoreCase) &&
            parts[1].Equals("members", StringComparison.OrdinalIgnoreCase) &&
            int.TryParse(parts[2], out _) &&
            (HttpMethods.IsGet(method) || HttpMethods.IsPut(method)))
        {
            return true;
        }

        if (parts.Length == 4 &&
            parts[0].Equals("api", StringComparison.OrdinalIgnoreCase) &&
            parts[1].Equals("members", StringComparison.OrdinalIgnoreCase) &&
            int.TryParse(parts[2], out _) &&
            parts[3].Equals("quote", StringComparison.OrdinalIgnoreCase) &&
            HttpMethods.IsGet(method))
        {
            return true;
        }

        return parts.Length == 4 &&
            parts[0].Equals("api", StringComparison.OrdinalIgnoreCase) &&
            parts[1].Equals("members", StringComparison.OrdinalIgnoreCase) &&
            int.TryParse(parts[2], out _) &&
            parts[3].Equals("payments", StringComparison.OrdinalIgnoreCase) &&
            HttpMethods.IsPost(method);
    }

    private static object SettingsDto(AppServices services)
    {
        var rates = services.Settings.GetRates();
        var proration = services.Settings.GetProration();
        var sponsorship = services.Settings.GetSponsorship();
        var network = services.Settings.GetNetwork();
        return new
        {
            postName = services.Settings.GetPostName(),
            postRate = rates.GetValueOrDefault(MembershipType.VfwPost),
            auxiliaryRate = rates.GetValueOrDefault(MembershipType.VfwAuxiliary),
            associateRate = rates.GetValueOrDefault(MembershipType.Associate),
            socialRate = rates.GetValueOrDefault(MembershipType.Social),
            sponsorLimitPost = SponsorshipRules.FormatLimit(sponsorship.LimitFor(MembershipType.VfwPost)),
            sponsorLimitAuxiliary = SponsorshipRules.FormatLimit(sponsorship.LimitFor(MembershipType.VfwAuxiliary)),
            sponsorLimitAssociate = SponsorshipRules.FormatLimit(sponsorship.LimitFor(MembershipType.Associate)),
            sponsorLimitSocial = SponsorshipRules.FormatLimit(sponsorship.LimitFor(MembershipType.Social)),
            prorationEnabled = proration.Enabled,
            cutoffMonth = proration.CutoffMonth,
            cutoffDay = proration.CutoffDay,
            chargeMode = proration.ChargeMode.ToString(),
            prorationPercent = proration.Percent,
            prorationFixedAmount = proration.FixedAmount,
            prorationTypes = proration.Types.Select(t => t.ToString()).ToArray(),
            webUiEnabled = network.WebUiEnabled,
            apiEnabled = network.ApiEnabled,
            accessMode = network.AccessMode,
            port = network.Port,
            serverRunning = services.Web.IsRunning,
            serverStatus = services.Web.StatusText,
            accessUrls = services.Web.AccessUrls,
            databasePath = services.DatabasePath,
            version = services.Updates.CurrentVersion.ToString(),
            inventoryEnabled = services.Plugins.IsEnabled(PluginRegistry.InventoryId),
            plugins = services.Plugins.List().Select(plugin => new { plugin.Id, plugin.Name, plugin.NavLabel, plugin.WebPageId, plugin.Enabled })
        };
    }

    private static UserAccount? CurrentUser(HttpContext http, AppServices services)
    {
        var idValue = http.User.FindFirstValue(ClaimTypes.NameIdentifier);
        return int.TryParse(idValue, out var id) ? services.Auth.GetById(id) : null;
    }

    private static IResult ExportFile(AppServices services, string kind, string format)
    {
        var excel = string.Equals(format, "xlsx", StringComparison.OrdinalIgnoreCase);
        var path = TempFile(excel ? ".xlsx" : ".csv");
        if (kind == "members")
        {
            if (excel) services.ImportExport.ExportMembersExcel(path);
            else services.ImportExport.ExportMembersCsv(path);
            return Download(path, excel ? "members.xlsx" : "members.csv");
        }

        if (excel) services.ImportExport.ExportPaymentsExcel(path);
        else services.ImportExport.ExportPaymentsCsv(path);
        return Download(path, excel ? "payments.xlsx" : "payments.csv");
    }

    private static IResult TemplateFile(AppServices services, string kind, string format)
    {
        var excel = string.Equals(format, "xlsx", StringComparison.OrdinalIgnoreCase);
        var path = TempFile(excel ? ".xlsx" : ".csv");
        if (kind == "members")
        {
            services.ImportExport.WriteMemberTemplate(path, excel);
            return Download(path, excel ? "member_template.xlsx" : "member_template.csv");
        }

        services.ImportExport.WritePaymentTemplate(path, excel);
        return Download(path, excel ? "payment_template.xlsx" : "payment_template.csv");
    }

    private static async Task<IResult> ImportFile(HttpRequest request, Func<string, ImportResult> import)
    {
        return await RunAsync(async () =>
        {
            var path = await SaveFormFile(request, null);
            try
            {
                return Results.Ok(import(path));
            }
            finally
            {
                TryDelete(path);
            }
        });
    }

    private static async Task<string> SaveFormFile(HttpRequest request, string? requiredExtension)
    {
        if (!request.HasFormContentType)
        {
            throw new InvalidOperationException("Choose a file to upload.");
        }

        var form = await request.ReadFormAsync();
        var file = form.Files.FirstOrDefault() ?? throw new InvalidOperationException("Choose a file to upload.");
        var path = await SaveUpload(file);
        if (!string.IsNullOrWhiteSpace(requiredExtension) &&
            !path.EndsWith(requiredExtension, StringComparison.OrdinalIgnoreCase) &&
            !file.FileName.EndsWith(requiredExtension, StringComparison.OrdinalIgnoreCase))
        {
            TryDelete(path);
            throw new InvalidOperationException("Choose a SQLite backup file.");
        }

        return path;
    }

    private static async Task<string> SaveUpload(IFormFile file)
    {
        var extension = Path.GetExtension(file.FileName);
        var path = Path.Combine(Path.GetTempPath(), "vfw-web-" + Guid.NewGuid().ToString("N") + extension);
        await using var stream = File.Create(path);
        await file.CopyToAsync(stream);
        return path;
    }

    private static IResult Download(string path, string fileName)
    {
        var bytes = File.ReadAllBytes(path);
        TryDelete(path);
        return Results.File(bytes, ContentType(fileName), fileName);
    }

    private static string TempFile(string extension) =>
        Path.Combine(Path.GetTempPath(), "vfw-web-" + Guid.NewGuid().ToString("N") + extension);

    private static string ContentType(string fileName) => Path.GetExtension(fileName).ToLowerInvariant() switch
    {
        ".csv" => "text/csv",
        ".xlsx" => "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
        ".pdf" => "application/pdf",
        ".jpg" or ".jpeg" => "image/jpeg",
        ".png" => "image/png",
        ".gif" => "image/gif",
        ".bmp" => "image/bmp",
        ".tif" or ".tiff" => "image/tiff",
        ".webp" => "image/webp",
        ".db" => "application/octet-stream",
        _ => "application/octet-stream"
    };

    private static string SafeName(string title)
    {
        var invalid = Path.GetInvalidFileNameChars();
        return new string(title.Select(ch => invalid.Contains(ch) ? '-' : ch).ToArray());
    }

    private static int? ParseOptionalId(string? value) =>
        int.TryParse(value, out var id) ? id : null;

    private static IResult Run(Func<IResult> action)
    {
        try
        {
            return action();
        }
        catch (Exception ex)
        {
            return Results.Json(new { error = ex.Message }, statusCode: StatusCodes.Status400BadRequest);
        }
    }

    private static async Task<IResult> RunAsync(Func<Task<IResult>> action)
    {
        try
        {
            return await action();
        }
        catch (Exception ex)
        {
            return Results.Json(new { error = ex.Message }, statusCode: StatusCodes.Status400BadRequest);
        }
    }

    private static void TryDelete(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch (IOException)
        {
        }
    }

    public sealed record LoginRequest(string? Username, string? Password);
    public sealed record MemberSaveRequest(
        string? FirstName,
        string? LastName,
        string? Type,
        string? Status,
        DateTime JoinDate,
        DateTime PeriodStart,
        DateTime PeriodEnd,
        string? NationalMemberNumber,
        string? StreetAddress,
        string? City,
        string? State,
        string? PostalCode,
        string? Phone,
        string? Email,
        DateTime? DateOfBirth,
        string? BranchOfService,
        int? SponsorId,
        bool IsLifeMember,
        bool IsGrandfathered,
        string? Notes,
        bool RecordOpeningPayment,
        decimal OpeningAmount,
        string? OpeningMethod);
    public sealed record PaymentSaveRequest(
        DateTime PaymentDate,
        decimal Amount,
        string? Method,
        DateTime PeriodStart,
        DateTime PeriodEnd,
        string? Notes);
    public sealed record SettingsSaveRequest(
        string PostName,
        decimal PostRate,
        decimal AuxiliaryRate,
        decimal AssociateRate,
        decimal SocialRate,
        string? SponsorLimitPost,
        string? SponsorLimitAuxiliary,
        string? SponsorLimitAssociate,
        string? SponsorLimitSocial,
        bool ProrationEnabled,
        int CutoffMonth,
        int CutoffDay,
        string ChargeMode,
        decimal ProrationPercent,
        decimal ProrationFixedAmount,
        string[]? ProrationTypes);
    public sealed record NetworkSaveRequest(bool WebUiEnabled, bool ApiEnabled, string AccessMode, int Port);
    public sealed record OfficerSaveRequest(string DisplayName, string Username, string Password, string? Role);
    public sealed record PasswordChangeRequest(string CurrentPassword, string NewPassword);
    public sealed record PluginSaveRequest(PluginToggleRequest[]? Plugins);
    public sealed record PluginToggleRequest(string? Id, bool Enabled);
    public sealed record InventoryVendorSaveRequest(int Id, string? Name, string? ContactName, string? Phone, string? Email, string? TypicalOrderDay, string? Notes);
    public sealed record InventoryItemSaveRequest(int Id, string? Sku, string? Name, string? Category, string? Unit, decimal OnHand, decimal ParLevel, decimal ReorderPoint, decimal UnitCost, int? VendorId);
    public sealed record InventoryOrderQtyRequest(decimal OrderQty);

    private static void MapInventory(RouteGroupBuilder authed, AppServices services)
    {
        authed.MapGet("/inventory/items", (string? q, string? category, bool lowStock = false) =>
        {
            InventoryCategory? parsed = MembershipLabels.TryParseCategory(category, out var value) && category is not "All categories" and not null and not ""
                ? value
                : null;
            return Results.Ok(services.Inventory.ListItems(q, parsed, lowStock).Select(InventoryItemDto));
        });
        authed.MapPost("/inventory/items", (InventoryItemSaveRequest request, HttpContext http) => Run(() =>
        {
            var user = CurrentUser(http, services);
            var saved = services.Inventory.SaveItem(ToItem(request), user?.DisplayName);
            services.Activity.Write(request.Id == 0 ? "Inventory item added" : "Inventory item updated", $"{saved.Sku} {saved.Name}");
            return Results.Ok(InventoryItemDto(saved));
        }));
        authed.MapGet("/inventory/vendors", () => Results.Ok(services.Inventory.ListVendors()));
        authed.MapPost("/inventory/vendors", (InventoryVendorSaveRequest request) => Run(() =>
        {
            var saved = services.Inventory.SaveVendor(new InventoryVendor
            {
                Id = request.Id,
                Name = request.Name ?? string.Empty,
                ContactName = request.ContactName,
                Phone = request.Phone,
                Email = request.Email,
                TypicalOrderDay = request.TypicalOrderDay,
                Notes = request.Notes
            });
            services.Activity.Write("Inventory vendor saved", saved.Name);
            return Results.Ok(saved);
        }));
        authed.MapGet("/inventory/orders", () => Results.Ok(services.Inventory.ListOrders().Select(InventoryOrderDto)));
        authed.MapPost("/inventory/orders", () => Run(() =>
        {
            var orders = services.Inventory.BuildDraftOrders();
            services.Activity.Write("Inventory orders created", $"Created {orders.Count} draft order(s).");
            return Results.Ok(orders.Select(InventoryOrderDto));
        }));
        authed.MapPut("/inventory/order-lines/{id:int}", (int id, InventoryOrderQtyRequest request) => Run(() =>
        {
            services.Inventory.UpdateOrderLine(id, request.OrderQty);
            services.Activity.Write("Inventory order updated", $"Updated order line {id}.");
            return Results.Ok(new { ok = true });
        }));
        authed.MapPost("/inventory/orders/{id:int}/ordered", (int id) => Run(() =>
        {
            services.Inventory.MarkOrdered(id);
            services.Activity.Write("Inventory order placed", $"Order {id} marked ordered.");
            return Results.Ok(new { ok = true });
        }));
        authed.MapPost("/inventory/orders/{id:int}/received", (int id, HttpContext http) => Run(() =>
        {
            var user = CurrentUser(http, services);
            services.Inventory.MarkReceived(id, user?.DisplayName);
            services.Activity.Write("Inventory order received", $"Order {id} received into stock.");
            return Results.Ok(new { ok = true });
        }));
        authed.MapGet("/inventory/export", (string format) => InventoryDownload(services, "stock", format));
        authed.MapGet("/inventory/template", (string format) => InventoryDownload(services, "template", format));
        authed.MapGet("/inventory/orders/export", (string format) => InventoryDownload(services, "orders", format));
        authed.MapPost("/inventory/import", async (HttpRequest request, HttpContext http) =>
        {
            return await RunAsync(async () =>
            {
                var path = await SaveFormFile(request, null);
                try
                {
                    var user = CurrentUser(http, services);
                    var result = services.InventoryFiles.Import(path, user?.DisplayName);
                    services.Activity.Write("Inventory imported", result.Summary);
                    return Results.Ok(result);
                }
                finally
                {
                    TryDelete(path);
                }
            });
        }).DisableAntiforgery();
    }

    private static IResult InventoryDownload(AppServices services, string kind, string format)
    {
        var excel = string.Equals(format, "xlsx", StringComparison.OrdinalIgnoreCase);
        var path = TempFile(excel ? ".xlsx" : ".csv");
        if (kind == "template")
        {
            services.InventoryFiles.WriteTemplate(path, excel);
            return Download(path, excel ? "inventory_template.xlsx" : "inventory_template.csv");
        }

        if (kind == "orders")
        {
            services.InventoryFiles.WriteOrders(path, excel);
            return Download(path, excel ? "inventory_orders.xlsx" : "inventory_orders.csv");
        }

        services.InventoryFiles.WriteStock(path, excel);
        return Download(path, excel ? "inventory.xlsx" : "inventory.csv");
    }

    private static InventoryItem ToItem(InventoryItemSaveRequest request)
    {
        if (!MembershipLabels.TryParseCategory(request.Category, out var category))
        {
            category = InventoryCategory.Other;
        }

        if (!MembershipLabels.TryParseUnit(request.Unit, out var unit))
        {
            unit = InventoryUnit.Each;
        }

        return new InventoryItem
        {
            Id = request.Id,
            Sku = request.Sku ?? string.Empty,
            Name = request.Name ?? string.Empty,
            Category = category,
            Unit = unit,
            OnHand = request.OnHand,
            ParLevel = request.ParLevel,
            ReorderPoint = request.ReorderPoint,
            UnitCost = request.UnitCost,
            VendorId = request.VendorId,
            Active = true
        };
    }

    private static object InventoryItemDto(InventoryItem item) => new
    {
        item.Id,
        item.Sku,
        item.Name,
        category = item.Category.ToString(),
        categoryName = MembershipLabels.CategoryName(item.Category),
        unit = item.Unit.ToString(),
        unitName = MembershipLabels.UnitName(item.Unit),
        item.OnHand,
        item.ParLevel,
        item.ReorderPoint,
        item.UnitCost,
        item.VendorId,
        vendorName = item.Vendor?.Name ?? string.Empty,
        item.IsLowStock,
        item.SuggestedOrderQty
    };

    private static object InventoryOrderDto(InventoryOrder order) => new
    {
        order.Id,
        order.VendorId,
        vendorName = order.Vendor?.Name ?? string.Empty,
        status = order.Status.ToString(),
        order.CreatedAt,
        lines = order.Lines.Select(line => new
        {
            line.Id,
            line.ItemId,
            sku = line.Item?.Sku ?? string.Empty,
            name = line.Item?.Name ?? string.Empty,
            onHand = line.Item?.OnHand ?? 0,
            line.SuggestedQty,
            line.OrderQty
        })
    };

    private static bool IsInventoryRequest(HttpRequest request)
    {
        var path = request.Path.Value ?? string.Empty;
        return path.StartsWith("/api/inventory", StringComparison.OrdinalIgnoreCase);
    }

    private static bool CanteenAllowed(HttpRequest request)
    {
        var path = request.Path.Value ?? string.Empty;
        var method = request.Method;
        if (path.Equals("/api/auth/me", StringComparison.OrdinalIgnoreCase) && HttpMethods.IsGet(method))
        {
            return true;
        }

        if (path.Equals("/api/auth/password", StringComparison.OrdinalIgnoreCase) && HttpMethods.IsPost(method))
        {
            return true;
        }

        if (path.Equals("/api/lookups", StringComparison.OrdinalIgnoreCase) && HttpMethods.IsGet(method))
        {
            return true;
        }

        if (path.Equals("/api/activity", StringComparison.OrdinalIgnoreCase) && HttpMethods.IsGet(method))
        {
            return true;
        }

        return path.StartsWith("/api/inventory", StringComparison.OrdinalIgnoreCase);
    }
}
