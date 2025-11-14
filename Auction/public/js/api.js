// Token management
function getAccessToken() {
    return localStorage.getItem("token");
}

function setAccessToken(token) {
    localStorage.setItem("token", token);
}

function clearTokens() {
    localStorage.removeItem("token");
}

async function refreshTokens() {
    try {
        const response = await fetch("/api/auth/refresh", {
            method: "POST",
            credentials: "include"
        });

        if (response.ok) {
            const data = await response.json();
            setAccessToken(data.token);
            return true;
        }
        return false;
    } catch (error) {
        console.error("Token refresh failed:", error);
        return false;
    }
}

function failAuthorization() {
    clearTokens();
    window.location.href = "/login.html";
}

// Main API fetch function with token refresh
export async function apiFetch(url, options = {}) {
    const token = localStorage.getItem("token");
    if (token) {
        options.headers = options.headers || {};
        options.headers.Authorization = "Bearer " + getAccessToken();
    }
    
    // Include credentials for cookie-based refresh tokens
    options.credentials = options.credentials || "include";

    let response = await fetch(url, options);

    // User has token but it's expired
    if (response.status === 401 && token) {
        const refreshed = await refreshTokens();
        if (!refreshed) {
            failAuthorization();
        }

        // retry the request once
        options.headers.Authorization = "Bearer " + getAccessToken();
        response = await fetch(url, options);
    }

    // If still unauthorized, something else is wrong
    if (response.status === 401) {
        failAuthorization();
    }

    return response;
}

// Auth API
export async function signup(name, email, password) {
    const response = await apiFetch("/api/auth/signup", {
        method: "POST",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify({ name: name, email: email, password: password })
    });
    return response;
}

export async function login(email, password) {
    const response = await fetch("/api/auth/login", {
        method: "POST",
        headers: { "Content-Type": "application/json" },
        credentials: "include",
        body: JSON.stringify({ email: email, password: password })
    });
    
    if (response.ok) {
        const data = await response.json();
        setAccessToken(data.token);
    }
    
    return response;
}

export async function getCurrentUser() {
    const response = await apiFetch("/api/users/me");
    if (response.ok) {
        return await response.json();
    }
    return null;
}

// Listings API
export async function getListings(filters = {}) {
    const params = new URLSearchParams();
    if (filters.search) params.append("search", filters.search);
    if (filters.categoryId) params.append("categoryId", filters.categoryId);
    if (filters.minPrice) params.append("minPrice", filters.minPrice);
    if (filters.maxPrice) params.append("maxPrice", filters.maxPrice);
    if (filters.sortBy) params.append("sortBy", filters.sortBy);
    if (filters.status) params.append("status", filters.status);
    if (filters.sellerId) params.append("sellerId", filters.sellerId);
    if (filters.includeEnded) params.append("includeEnded", filters.includeEnded);
    if (filters.page) params.append("page", filters.page);
    if (filters.pageSize) params.append("pageSize", filters.pageSize);

    const response = await apiFetch(`/api/listings?${params.toString()}`);
    if (response.ok) {
        return await response.json();
    }
    return [];
}

export async function getListing(id) {
    const response = await apiFetch(`/api/listings/${id}`);
    if (response.ok) {
        return await response.json();
    }
    return null;
}

export async function createListing(title, description, startingPrice, endTime) {
    const response = await apiFetch("/api/listings", {
        method: "POST",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify({
            title: title,
            description: description,
            startingPrice: startingPrice,
            endTime: endTime
        })
    });
    return response;
}

export async function updateListing(id, updates) {
    const response = await apiFetch(`/api/listings/${id}`, {
        method: "PATCH",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify(updates)
    });
    return response;
}

export async function deleteListing(id) {
    const response = await apiFetch(`/api/listings/${id}`, {
        method: "DELETE"
    });
    return response;
}

// Bids API
export async function placeBid(listingId, amount) {
    const response = await apiFetch(`/api/listings/${listingId}/bids`, {
        method: "POST",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify({ amount: amount })
    });
    return response;
}

export async function getBids(listingId) {
    const response = await apiFetch(`/api/listings/${listingId}/bids`);
    if (response.ok) {
        return await response.json();
    }
    return [];
}

// Long polling for bids
export async function pollBids(listingId, onUpdate) {
    let isPolling = true;
    
    const poll = async () => {
        if (!isPolling) return;
        
        try {
            const response = await apiFetch(`/api/bids/poll?listingId=${listingId}`);
            if (response.ok) {
                const data = await response.json();
                // Server returns { updates: [...] }
                if (data && data.updates && Array.isArray(data.updates)) {
                    data.updates.forEach(update => {
                        if (onUpdate) {
                            onUpdate(update);
                        }
                    });
                }
            } else if (response.status === 401) {
                // Unauthorized - stop polling
                isPolling = false;
                return;
            } else if (response.status !== 200) {
                // If there's an error, wait a bit before retrying
                await new Promise(resolve => setTimeout(resolve, 1000));
            }
        } catch (error) {
            console.error("Bid polling error:", error);
            // Wait before retrying on error
            await new Promise(resolve => setTimeout(resolve, 1000));
        }
        
        // Continue polling immediately after response (long poll keeps connection open until update or timeout)
        if (isPolling) {
            poll();
        }
    };
    
    poll();
    
    // Return a function to stop polling
    return () => { isPolling = false; };
}

// Notifications API
export async function getNotifications() {
    const response = await apiFetch("/api/users/me/notifications");
    if (response.ok) {
        return await response.json();
    }
    return [];
}

export async function markNotificationRead(id) {
    const response = await apiFetch(`/api/users/me/notifications/${id}`, {
        method: "PATCH"
    });
    return response;
}

// Long polling for notifications
export async function pollNotifications(onNotification) {
    let isPolling = true;
    
    const poll = async () => {
        if (!isPolling) return;
        
        try {
            const response = await apiFetch("/api/notifications/poll");
            if (response.ok) {
                const data = await response.json();
                // Server returns { updates: [...] }
                if (data && data.updates && Array.isArray(data.updates)) {
                    data.updates.forEach(notification => {
                        if (onNotification) {
                            onNotification(notification);
                        }
                    });
                }
            } else if (response.status === 401) {
                // Unauthorized - stop polling
                isPolling = false;
                return;
            } else if (response.status !== 200) {
                // If there's an error, wait a bit before retrying
                await new Promise(resolve => setTimeout(resolve, 1000));
            }
        } catch (error) {
            console.error("Notification polling error:", error);
            // Wait before retrying on error
            await new Promise(resolve => setTimeout(resolve, 1000));
        }
        
        // Continue polling immediately after response (long poll keeps connection open until update or timeout)
        if (isPolling) {
            poll();
        }
    };
    
    poll();
    
    // Return a function to stop polling
    return () => { isPolling = false; };
}

// Wallet API
export async function getWallet() {
    const response = await apiFetch("/api/users/me/wallet");
    if (response.ok) {
        return await response.json();
    }
    return null;
}

export async function deposit(amount, note) {
    const response = await apiFetch("/api/wallet/deposit", {
        method: "POST",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify({ amount: amount, note: note || null })
    });
    return response;
}

export async function withdraw(amount, note) {
    const response = await apiFetch("/api/wallet/withdraw", {
        method: "POST",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify({ amount: amount, note: note || null })
    });
    return response;
}

// Watchlist API
export async function getWatchlist() {
    const response = await apiFetch("/api/users/me/watchlist");
    if (response.ok) {
        return await response.json();
    }
    return [];
}

export async function addToWatchlist(listingId) {
    const response = await apiFetch(`/api/watchlist/${listingId}`, {
        method: "POST"
    });
    return response;
}

export async function removeFromWatchlist(listingId) {
    const response = await apiFetch(`/api/watchlist/${listingId}`, {
        method: "DELETE"
    });
    return response;
}

