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

        listings.forEach(listing => {
            const card = createListingCard(listing);
            grid.appendChild(card);
        });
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

function createListingCard(listing) {
    const card = document.createElement('a');
    card.href = `/listing.html?id=${listing.id}`;
    card.className = 'listing-card';

    const endTime = new Date(listing.endTime);
    const isActive = endTime > new Date() && listing.status === 'active';
    const statusClass = isActive ? 'active' : 'closed';
    const statusText = isActive ? 'Active' : 'Closed';

    card.innerHTML = `
        <h3>${escapeHtml(listing.title)}</h3>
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
        sortBy: document.getElementById('sortSelect')?.value || undefined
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
    currentFilters = {};
    loadListings();
}

function formatPrice(price) {
    return parseFloat(price).toFixed(2);
}

function formatDate(date) {
    return new Date(date).toLocaleString();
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
