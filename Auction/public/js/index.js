import * as api from './api.js';
import { showToast } from './toast.js';

let currentFilters = {};
let currentUser = null;

// Initialize page
async function init() {
    await checkAuth();
    await loadListings();
    setupEventListeners();
}

async function checkAuth() {
    const token = localStorage.getItem('token');
    if (token) {
        currentUser = await api.getCurrentUser();
        if (currentUser) {
            const userNameEl = document.getElementById('userName');
            const authLinkEl = document.getElementById('authLink');
            if (userNameEl) userNameEl.textContent = currentUser.name || currentUser.email;
            if (authLinkEl) {
                authLinkEl.textContent = 'Logout';
                authLinkEl.href = '#';
                authLinkEl.onclick = (e) => {
                    e.preventDefault();
                    localStorage.removeItem('token');
                    window.location.href = '/login.html';
                };
            }
            // Show "my listings" checkbox if user is logged in
            const myListingsGroup = document.getElementById('myListingsCheckboxGroup');
            if (myListingsGroup) {
                myListingsGroup.style.display = 'block';
            }
        }
    }
}

function setupEventListeners() {
    const searchInput = document.getElementById('searchInput');
    if (searchInput) {
        searchInput.addEventListener('keypress', (e) => {
            if (e.key === 'Enter') {
                applyFilters();
            }
        });
    }
}

async function loadListings(filters = {}) {
    const container = document.getElementById('listingsContainer');
    if (!container) return;

    container.innerHTML = '<div class="loading">Loading listings...</div>';

    try {
        const listings = await api.getListings(filters);
        
        if (listings.length === 0) {
            container.innerHTML = `
                <div class="empty-state">
                    <h2>No listings found</h2>
                    <p>Try adjusting your filters or check back later.</p>
                </div>
            `;
            return;
        }

        container.innerHTML = '<div class="listings-grid"></div>';
        const grid = container.querySelector('.listings-grid');

        for (const listing of listings) {
            const card = await createListingCard(listing);
            grid.appendChild(card);
        }
    } catch (error) {
        console.error('Error loading listings:', error);
        container.innerHTML = `
            <div class="empty-state">
                <h2>Error loading listings</h2>
                <p>Please try again later.</p>
            </div>
        `;
    }
}

async function createListingCard(listing) {
    const card = document.createElement('a');
    card.href = `/listing.html?id=${listing.id}`;
    card.className = 'listing-card';

    const endTime = new Date(listing.endTime);
    const isActive = endTime > new Date() && listing.status === 'active';
    const statusClass = isActive ? 'active' : 'closed';
    const statusText = isActive ? 'Active' : 'Closed';
    const isMyListing = currentUser && currentUser.id === listing.sellerId;
    
    // Check if user has highest bid
    let isHighestBidder = false;
    if (currentUser) {
        try {
            const bids = await api.getBids(listing.id);
            if (bids.length > 0) {
                const highestBid = bids.reduce((max, b) => parseFloat(b.amount) > parseFloat(max.amount) ? b : max, bids[0]);
                isHighestBidder = highestBid.bidderId === currentUser.id;
            }
        } catch (error) {
            // Ignore errors
        }
    }
    
    const myListingBadge = isMyListing 
        ? '<span class="listing-badge badge-my-listing">My Listing</span>' 
        : '';
    const highestBidderBadge = isHighestBidder && !isMyListing
        ? '<span class="listing-badge badge-highest-bidder">Highest Bid</span>' 
        : '';

    card.innerHTML = `
        <h3><span>${escapeHtml(listing.title)}</span>${myListingBadge}${highestBidderBadge}</h3>
        <div class="description">${escapeHtml(listing.description || '')}</div>
        <div class="price">$${formatPrice(listing.currentPrice || listing.startingPrice || 0)}</div>
        <div class="meta">
            <span>Ends: ${formatDate(endTime)}</span>
            <span class="status ${statusClass}">${statusText}</span>
        </div>
    `;

    return card;
}

function applyFilters() {
    currentFilters = {
        search: document.getElementById('searchInput')?.value || undefined,
        minPrice: document.getElementById('minPriceInput')?.value || undefined,
        maxPrice: document.getElementById('maxPriceInput')?.value || undefined,
        sortBy: document.getElementById('sortSelect')?.value || undefined,
        includeEnded: document.getElementById('includeClosedCheckbox')?.checked ? true : undefined,
        sellerId: document.getElementById('myListingsCheckbox')?.checked && currentUser ? currentUser.id : undefined
    };

    // Remove undefined values
    Object.keys(currentFilters).forEach(key => {
        if (currentFilters[key] === undefined) {
            delete currentFilters[key];
        }
    });

    loadListings(currentFilters);
}

function clearFilters() {
    document.getElementById('searchInput').value = '';
    document.getElementById('minPriceInput').value = '';
    document.getElementById('maxPriceInput').value = '';
    document.getElementById('sortSelect').value = 'newest';
    document.getElementById('includeClosedCheckbox').checked = false;
    document.getElementById('myListingsCheckbox').checked = false;
    currentFilters = {};
    loadListings();
}

function formatPrice(price) {
    return parseFloat(price).toFixed(2);
}

function formatDate(date) {
    const d = new Date(date);
    const year = d.getFullYear();
    const month = String(d.getMonth() + 1).padStart(2, '0');
    const day = String(d.getDate()).padStart(2, '0');
    const hours = String(d.getHours()).padStart(2, '0');
    const minutes = String(d.getMinutes()).padStart(2, '0');
    return `${year}-${month}-${day} ${hours}:${minutes}`;
}

function escapeHtml(text) {
    const div = document.createElement('div');
    div.textContent = text;
    return div.innerHTML;
}

// Make functions available globally for onclick handlers
window.applyFilters = applyFilters;
window.clearFilters = clearFilters;

// Start notification polling if user is logged in
function startNotificationPolling() {
    if (!localStorage.getItem('token')) return;

    api.pollNotifications((notification) => {
        if (notification.type === 'notification') {
            showToast('Notification', notification.content || 'You have a new notification');
        }
    });
}

init();
startNotificationPolling();
