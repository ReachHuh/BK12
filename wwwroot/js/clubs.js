$(function () {
    console.log("Clubs page loaded");
    loadClubs();
    loadClubOwners();
});

function escapeHtml(val) {
    return $("<div>").text(val == null ? "" : String(val)).html();
}

function formatDate(val) {
    return val ? escapeHtml(new Date(val).toLocaleDateString()) : "N/A";
}

function renderClubOwnerView(clubs) {
    if (!clubs.length) {
        return `
            <div style="text-align: center; padding: 40px 20px;">
                <p style="color: #fff; font-size: 18px; margin-bottom: 20px;">
                    No club found.
                </p>
                <a href="/Clubs/ClubRequest"
                   style="
                       display: inline-block;
                       padding: 12px 32px;
                       background-color: #050A2E;
                       color: #E3A649;
                       border: 2px solid #E3A649;
                       border-radius: 8px;
                       font-size: 16px;
                       font-weight: 600;
                       letter-spacing: 0.5px;
                       text-decoration: none;
                       transition: all 0.3s ease;
                       box-shadow: 0 4px 12px rgba(227, 166, 73, 0.25);
                   "
                   onmouseover="this.style.backgroundColor='#E3A649'; this.style.color='#050A2E'; this.style.transform='translateY(-2px)';"
                   onmouseout="this.style.backgroundColor='#050A2E'; this.style.color='#E3A649'; this.style.transform='translateY(0)';">
                    Request a Club
                </a>
            </div>`;
    }

    const club = clubs[0];
    const statusBadgeClass = club.inactive ? "bg-secondary text-white" : "bg-success text-white";
    const statusText = club.inactive ? "Inactive" : "Active";
    const ownerName = escapeHtml(club.owner_Name || "N/A");
    const logoUrl = escapeHtml(club.logo_URL || "https://via.placeholder.com/120");

    return `
        <div class="card text-light shadow-lg mb-4" style="background-color: #050A2E; border: 2px solid #ffc107; border-radius: 15px;">
            <div class="card-header text-dark d-flex justify-content-between align-items-center" style="background-color: #ffc107; border-top-left-radius: 13px; border-top-right-radius: 13px;">
                <span class="badge ${statusBadgeClass} px-3 py-2" style="font-size: 0.9rem;">${statusText}</span>
                <h4 class="mb-0 fw-bold mx-auto">Club Information</h4>
                <button type="button" class="btn btn-dark btn-sm rounded-circle p-2" title="Edit" style="background-color: #050A2E; border-color: #050A2E;">
                    ✎
                </button>
            </div>
            <div class="card-body p-4" style="background-color: #050A2E; border-bottom-left-radius: 15px; border-bottom-right-radius: 15px;">
                <div class="row align-items-center mb-4">
                    <div class="col-md-3 text-center mb-3 mb-md-0">
                        <img src="${logoUrl}" alt="Club Logo" class="img-fluid rounded" style="max-height: 120px; object-fit: contain;">
                    </div>
                    <div class="col-md-9">
                        <h2 class="fw-bold mb-2 text-white">${escapeHtml(club.club_Name)}</h2>
                        <p class="mb-1 text-light"><strong>Owner :</strong> ${ownerName}</p>
                        <p class="mb-0 text-light"><strong>Created Date :</strong> ${formatDate(club.created_Date)}</p>
                    </div>
                </div>

                <div class="mb-4">
                    <h5 class="fw-bold mb-2" style="color: #ffc107;">Description:</h5>
                    <p class="text-light" style="line-height: 1.6;">${escapeHtml(club.description ?? "No description available.")}</p>
                </div>

                <hr style="border-color: #ffc107; opacity: 0.5;">

                <div class="d-flex justify-content-between text-muted small px-1">
                    <span style="color: #a0aec0;">ID: #${escapeHtml(club.club_ID)}</span>
                    <span style="color: #a0aec0;">Updated Date : ${formatDate(club.updated_Date)}</span>
                </div>
            </div>
        </div>
    `;
}

function renderAdminTable(clubs) {
    if (!clubs.length) {
        return "<p>No clubs found.</p>";
    }

    const rows = clubs.map(club => `
        <tr>
            <td>${escapeHtml(club.club_ID)}</td>
            <td>${escapeHtml(club.club_Name)}</td>
            <td>${escapeHtml(club.description ?? "")}</td>
            <td>${club.inactive ? "Inactive" : "Active"}</td>
            <td>
                <button type="button" class="btn btn-primary btn-sm">Edit</button>
                <button type="button" class="btn btn-danger btn-sm">Deactivate</button>
            </td>
        </tr>
    `).join("");

    return `
        <table class="table table-bordered">
            <thead>
                <tr>
                    <th>Club ID</th>
                    <th>Club Name</th>
                    <th>Description</th>
                    <th>Status</th>
                    <th>Actions</th>
                </tr>
            </thead>
            <tbody>${rows}</tbody>
        </table>
    `;
}

async function loadClubs() {
    try {
        const clubs = await AjaxHelper.getJson("/Clubs/GetClubs");
        const list = Array.isArray(clubs) ? clubs : [];
        let html = "";

        if (typeof isAdmin !== "undefined" && isAdmin) {
            html += `
                <div class="mb-3">
                    <button type="button" class="btn btn-primary" id="btnAddClub">+ Add Club</button>
                </div>
            `;
        }

        if (typeof isClubOwner !== "undefined" && isClubOwner) {
            html += renderClubOwnerView(list);
        }

        if (typeof isAdmin !== "undefined" && isAdmin) {
            html += renderAdminTable(list);
        }

        $("#clubContent").html(html);
    } catch (xhr) {
        console.log("Error:", xhr && xhr.status);
        $("#clubContent").html("<p>Unable to load clubs.</p>");
    }
}

async function loadClubOwners() {
    try {
        const owners = await AjaxHelper.getJson("/Clubs/GetClubOwners");
        console.log("Club owners:", owners);
    } catch (xhr) {
        console.log("Error loading club owners:", xhr && xhr.status);
    }
}