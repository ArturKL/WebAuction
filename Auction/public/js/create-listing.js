import * as api from './api.js';
import { showToast } from './toast.js';

let currentUser = null;

// Initialize page
async function init() {
    await checkAuth();
    setupForm();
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

function setupForm() {
    const form = document.getElementById('createListingForm');
    if (!form) return;

    // Set minimum end time to now
    const endTimeInput = document.getElementById('endTime');
    if (endTimeInput) {
        const now = new Date();
        now.setMinutes(now.getMinutes() + 1); // At least 1 minute in the future
        // Format for datetime-local input (YYYY-MM-DDTHH:mm)
        const year = now.getFullYear();
        const month = String(now.getMonth() + 1).padStart(2, '0');
        const day = String(now.getDate()).padStart(2, '0');
        const hours = String(now.getHours()).padStart(2, '0');
        const minutes = String(now.getMinutes()).padStart(2, '0');
        endTimeInput.min = `${year}-${month}-${day}T${hours}:${minutes}`;
    }

    form.addEventListener('submit', async (e) => {
        e.preventDefault();
        clearErrors();

        const title = document.getElementById('title').value.trim();
        const description = document.getElementById('description').value.trim();
        const startingPrice = parseFloat(document.getElementById('startingPrice').value);
        const endTime = document.getElementById('endTime').value;

        // Validation
        let isValid = true;

        if (!title || title.length < 3) {
            showError('titleError', 'Title must be at least 3 characters');
            isValid = false;
        }

        if (!description || description.length < 10) {
            showError('descriptionError', 'Description must be at least 10 characters');
            isValid = false;
        }

        if (!startingPrice || startingPrice <= 0) {
            showError('startingPriceError', 'Starting price must be greater than 0');
            isValid = false;
        }

        if (!endTime) {
            showError('endTimeError', 'End time is required');
            isValid = false;
        } else {
            const endDate = new Date(endTime);
            if (endDate <= new Date()) {
                showError('endTimeError', 'End time must be in the future');
                isValid = false;
            }
        }

        if (!isValid) return;

        // Disable form
        const submitBtn = form.querySelector('button[type="submit"]');
        submitBtn.disabled = true;
        submitBtn.textContent = 'Creating...';

        try {
            // Convert local datetime to ISO string
            const endTimeISO = new Date(endTime).toISOString();

            const response = await api.createListing(title, description, startingPrice, endTimeISO);

            if (response.ok) {
                const data = await response.json();
                showToast('Success', 'Listing created successfully!');
                setTimeout(() => {
                    window.location.href = `/listing.html?id=${data.id}`;
                }, 1000);
            } else {
                const data = await response.json();
                showError('formError', data.error || 'Failed to create listing');
            }
        } catch (error) {
            console.error('Error creating listing:', error);
            showError('formError', 'An error occurred. Please try again.');
        } finally {
            submitBtn.disabled = false;
            submitBtn.textContent = 'Create Listing';
        }
    });
}

function showError(elementId, message) {
    const errorEl = document.getElementById(elementId);
    if (errorEl) {
        errorEl.textContent = message;
        errorEl.classList.add('show');
    }
}

function clearErrors() {
    document.querySelectorAll('.form-error').forEach(el => {
        el.classList.remove('show');
        el.textContent = '';
    });
}

function startNotificationPolling() {
    if (!localStorage.getItem('token')) return;

    api.pollNotifications((notification) => {
        if (notification.type === 'notification') {
            showToast('Notification', notification.content || 'You have a new notification');
        }
    });
}

function setQuickTime(amount, unit) {
    const endTimeInput = document.getElementById('endTime');
    if (!endTimeInput) return;

    const now = new Date();
    let futureTime = new Date(now);

    switch (unit) {
        case 'hour':
            futureTime.setHours(now.getHours() + amount);
            break;
        case 'day':
            futureTime.setDate(now.getDate() + amount);
            break;
        case 'week':
            futureTime.setDate(now.getDate() + (amount * 7));
            break;
        case 'month':
            futureTime.setMonth(now.getMonth() + amount);
            break;
    }

    // Format for datetime-local input (YYYY-MM-DDTHH:mm) in 24-hour format
    const year = futureTime.getFullYear();
    const month = String(futureTime.getMonth() + 1).padStart(2, '0');
    const day = String(futureTime.getDate()).padStart(2, '0');
    const hours = String(futureTime.getHours()).padStart(2, '0');
    const minutes = String(futureTime.getMinutes()).padStart(2, '0');
    endTimeInput.value = `${year}-${month}-${day}T${hours}:${minutes}`;
}

// Make function available globally
window.setQuickTime = setQuickTime;

init();
startNotificationPolling();

