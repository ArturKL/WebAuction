import * as api from './api.js';
import { showToast } from './toast.js';

let currentUser = null;

// Initialize page
async function init() {
    await checkAuth();
    await loadWatchlist();
    startNotificationPolling();
}

async function checkAuth() {
    const token = localStorage.getItem('token');
    if (!token) {
        window.location.href = '/login.html';
        return;
    }

    currentUser = await api.getCurrentUser();
    if (!currentUser) {
        window.location.href = '/login.html';
        return;
    }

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

async function loadWatchlist() {
    const container = document.getElementById('watchlistContainer');
    if (!container) return;

    container.innerHTML = '<div class="loading">Loading watchlist...</div>';

    try {
        const listings = await api.getWatchlist();
        
        if (listings.length === 0) {
            container.innerHTML = `
                <div class="empty-state">
                    <h2>Your watchlist is empty</h2>
                    <p>Start watching listings to see them here.</p>
                    <a href="/index.html" class="btn btn-primary" style="margin-top: var(--spacing-md);">Browse Listings</a>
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
        console.error('Error loading watchlist:', error);
        container.innerHTML = `
            <div class="empty-state">
                <h2>Error loading watchlist</h2>
                <p>Please try again later.</p>
            </div>
        `;
    }
}

function createListingCard(listing) {
    const card = document.createElement('div');
    card.className = 'listing-card';
    card.style.cursor = 'pointer';
    card.onclick = () => {
        window.location.href = `/listing.html?id=${listing.id}`;
    };

    const endTime = new Date(listing.endTime);
    const isActive = endTime > new Date() && listing.status === 'active';
    const statusClass = isActive ? 'active' : 'closed';
    const statusText = isActive ? 'Active' : 'Closed';

    card.innerHTML = `
        <div style="display: flex; justify-content: space-between; align-items: start; margin-bottom: var(--spacing-sm);">
            <h3 style="flex: 1;">${escapeHtml(listing.title)}</h3>
            <button class="btn btn-outline" style="padding: 0.25rem 0.5rem; font-size: 0.75rem;" onclick="event.stopPropagation(); removeFromWatchlist(${listing.id})">Remove</button>
        </div>
        <div class="description">${escapeHtml(listing.description || '')}</div>
        <div class="price">$${formatPrice(listing.currentPrice || listing.startingPrice || 0)}</div>
        <div class="meta">
            <span>Ends: ${formatDate(endTime)}</span>
            <span class="status ${statusClass}">${statusText}</span>
        </div>
    `;

    return card;
}

async function removeFromWatchlist(listingId) {
    try {
        const response = await api.removeFromWatchlist(listingId);
        
        if (response.ok) {
            showToast('Success', 'Removed from watchlist');
            await loadWatchlist();
        } else {
            showToast('Error', 'Failed to remove from watchlist');
        }
    } catch (error) {
        console.error('Error removing from watchlist:', error);
        showToast('Error', 'An error occurred');
    }
}

function startNotificationPolling() {
    if (!localStorage.getItem('token')) return;

    api.pollNotifications((notification) => {
        if (notification.type === 'notification') {
            showToast('Notification', notification.content || 'You have a new notification');
        }
    });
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

// Make function available globally for onclick handler
window.removeFromWatchlist = removeFromWatchlist;

init();
startNotificationPolling();

