import * as api from './api.js';
import { showToast } from './toast.js';

let listingId = null;
let currentUser = null;
let bidPollingActive = false;
let stopBidPolling = null;
let stopNotificationPolling = null;
let isInWatchlist = false;

// Initialize page
async function init() {
    // Get listing ID from URL
    const urlParams = new URLSearchParams(window.location.search);
    listingId = parseInt(urlParams.get('id'));

    if (!listingId) {
        window.location.href = '/error.html?code=404';
        return;
    }

    await checkAuth();
    await loadListing();
    await loadBids();
    setupBidForm();
    startBidPolling();
    startNotificationPolling();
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

async function loadListing() {
    const container = document.getElementById('listingContainer');
    if (!container) return;

    try {
        const listing = await api.getListing(listingId);
        
        if (!listing) {
            window.location.href = '/error.html?code=404';
            return;
        }

        const endTime = new Date(listing.endTime);
        const isActive = endTime > new Date() && listing.status === 'active';
        const canBid = isActive && currentUser && currentUser.id !== listing.sellerId;

        // Check if in watchlist
        if (currentUser) {
            const watchlist = await api.getWatchlist();
            isInWatchlist = watchlist.some(l => l.id === listing.id);
        }

        const watchlistButton = currentUser && currentUser.id !== listing.sellerId
            ? `<button class="btn ${isInWatchlist ? 'btn-secondary' : 'btn-outline'}" id="watchlistBtn" onclick="toggleWatchlist()">
                ${isInWatchlist ? 'Remove from Watchlist' : 'Add to Watchlist'}
               </button>`
            : '';

        container.innerHTML = `
            <div class="listing-detail">
                <div style="display: flex; justify-content: space-between; align-items: start; margin-bottom: var(--spacing-md);">
                    <h1 style="flex: 1;">${escapeHtml(listing.title)}</h1>
                    ${watchlistButton}
                </div>
                <div class="price-section">
                    <span class="current-price">$${formatPrice(listing.currentPrice || listing.startingPrice || 0)}</span>
                    <span class="starting-price">Starting: $${formatPrice(listing.startingPrice || 0)}</span>
                </div>
                <div class="description">${escapeHtml(listing.description || '')}</div>
                <div class="meta-info">
                    <div class="meta-info-item">
                        <label>Status</label>
                        <value>${listing.status || 'active'}</value>
                    </div>
                    <div class="meta-info-item">
                        <label>Ends At</label>
                        <value>${formatDate(endTime)}</value>
                    </div>
                </div>
            </div>
        `;

        // Show bid form if user can bid
        const bidSection = document.getElementById('bidSection');
        if (bidSection && canBid) {
            bidSection.style.display = 'block';
            const bidAmountInput = document.getElementById('bidAmount');
            if (bidAmountInput) {
                const currentPrice = parseFloat(listing.currentPrice || listing.startingPrice || 0);
                const minBid = currentPrice + 0.01;
                bidAmountInput.min = minBid.toFixed(2);
                bidAmountInput.placeholder = `Minimum: $${minBid.toFixed(2)}`;
                bidAmountInput.value = minBid.toFixed(2);
            }
        } else if (bidSection) {
            bidSection.style.display = 'none';
        }
    } catch (error) {
        console.error('Error loading listing:', error);
        container.innerHTML = `
            <div class="empty-state">
                <h2>Error loading listing</h2>
                <p>Please try again later.</p>
            </div>
        `;
    }
}

async function loadBids() {
    const container = document.getElementById('bidsContainer');
    if (!container) return;

    try {
        const bids = await api.getBids(listingId);
        
        if (bids.length === 0) {
            container.innerHTML = '<div class="empty-state"><p>No bids yet. Be the first to bid!</p></div>';
            return;
        }

        container.innerHTML = '';
        bids.forEach(bid => {
            const bidItem = createBidItem(bid);
            container.appendChild(bidItem);
        });
    } catch (error) {
        console.error('Error loading bids:', error);
        container.innerHTML = '<div class="empty-state"><p>Error loading bids.</p></div>';
    }
}

function createBidItem(bid) {
    const item = document.createElement('div');
    item.className = 'bid-item';
    item.innerHTML = `
        <div>
            <div class="bid-amount">$${formatPrice(bid.amount)}</div>
            <div class="bid-time">${formatDate(new Date(bid.bidTime))}</div>
        </div>
    `;
    return item;
}

function setupBidForm() {
    const form = document.getElementById('bidForm');
    if (!form) return;

    form.addEventListener('submit', async (e) => {
        e.preventDefault();
        
        const amountInput = document.getElementById('bidAmount');
        const amount = parseFloat(amountInput.value);

        // Validation
        const errorEl = document.getElementById('bidAmountError');
        if (errorEl) {
            errorEl.classList.remove('show');
            errorEl.textContent = '';
        }

        if (!amount || amount <= 0) {
            if (errorEl) {
                errorEl.textContent = 'Please enter a valid bid amount';
                errorEl.classList.add('show');
            }
            return;
        }

        // Disable form
        const submitBtn = form.querySelector('button[type="submit"]');
        submitBtn.disabled = true;
        submitBtn.textContent = 'Placing bid...';

        try {
            const response = await api.placeBid(listingId, amount);

            if (response.ok) {
                showToast('Success', 'Bid placed successfully!');
                amountInput.value = '';
                await loadListing();
                await loadBids();
                
                // Update minimum bid amount
                const listing = await api.getListing(listingId);
                if (listing && amountInput) {
                    const minBid = parseFloat(listing.currentPrice || listing.startingPrice || 0) + 0.01;
                    amountInput.min = minBid.toFixed(2);
                    amountInput.placeholder = `Minimum: $${minBid.toFixed(2)}`;
                }
            } else {
                const data = await response.json();
                const errorMessage = data.error || 'Failed to place bid';
                if (errorEl) {
                    errorEl.textContent = errorMessage;
                    errorEl.classList.add('show');
                }
                showToast('Error', errorMessage);
            }
        } catch (error) {
            console.error('Error placing bid:', error);
            if (errorEl) {
                errorEl.textContent = 'An error occurred. Please try again.';
                errorEl.classList.add('show');
            }
        } finally {
            submitBtn.disabled = false;
            submitBtn.textContent = 'Place Bid';
        }
    });
}

function startBidPolling() {
    if (bidPollingActive) return;
    bidPollingActive = true;

    stopBidPolling = api.pollBids(listingId, async (update) => {
        if (update.type === 'bid_update') {
            // Reload bids and listing to show new bid
            await loadBids();
            await loadListing();
        }
    });
}

function startNotificationPolling() {
    if (!localStorage.getItem('token')) return;

    stopNotificationPolling = api.pollNotifications((notification) => {
        if (notification.type === 'notification') {
            showToast('Notification', notification.content || 'You have a new notification');
        }
    });
}

async function toggleWatchlist() {
    if (!currentUser) {
        window.location.href = '/login.html';
        return;
    }

    try {
        let response;
        if (isInWatchlist) {
            response = await api.removeFromWatchlist(listingId);
        } else {
            response = await api.addToWatchlist(listingId);
        }

        if (response.ok) {
            isInWatchlist = !isInWatchlist;
            const btn = document.getElementById('watchlistBtn');
            if (btn) {
                btn.textContent = isInWatchlist ? 'Remove from Watchlist' : 'Add to Watchlist';
                btn.className = `btn ${isInWatchlist ? 'btn-secondary' : 'btn-outline'}`;
            }
            showToast('Success', isInWatchlist ? 'Added to watchlist' : 'Removed from watchlist');
        } else {
            showToast('Error', 'Failed to update watchlist');
        }
    } catch (error) {
        console.error('Error toggling watchlist:', error);
        showToast('Error', 'An error occurred');
    }
}

// Make function available globally
window.toggleWatchlist = toggleWatchlist;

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

init();

