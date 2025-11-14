import * as api from './api.js';
import { showToast } from './toast.js';

let currentUser = null;

// Initialize page
async function init() {
    await checkAuth();
    await loadWallet();
    setupForms();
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

async function loadWallet() {
    try {
        const wallet = await api.getWallet();
        
        if (wallet) {
            const balanceEl = document.getElementById('walletBalance');
            if (balanceEl) {
                balanceEl.textContent = `$${formatPrice(wallet.balance || 0)}`;
            }

            // Load transactions
            const transactionsContainer = document.getElementById('transactionsContainer');
            if (transactionsContainer) {
                if (!wallet.recentTransactions || wallet.recentTransactions.length === 0) {
                    transactionsContainer.innerHTML = '<div class="empty-state"><p>No transactions yet.</p></div>';
                } else {
                    transactionsContainer.innerHTML = '';
                    wallet.recentTransactions.forEach(transaction => {
                        const item = createTransactionItem(transaction);
                        transactionsContainer.appendChild(item);
                    });
                }
            }
        }
    } catch (error) {
        console.error('Error loading wallet:', error);
        showToast('Error', 'Failed to load wallet information');
    }
}

function createTransactionItem(transaction) {
    const item = document.createElement('div');
    item.className = 'transaction-item';
    
    const isPositive = transaction.type === 'deposit' || transaction.type === 'refund' || transaction.type === 'bid_refund';
    const amountClass = isPositive ? 'positive' : 'negative';
    const amountPrefix = isPositive ? '+' : '-';

    item.innerHTML = `
        <div>
            <div style="font-weight: 600; margin-bottom: 0.25rem;">${transaction.type || 'Transaction'}</div>
            <div style="font-size: 0.875rem; color: var(--text-secondary);">
                ${formatDate(new Date(transaction.createdAt))}
                ${transaction.note ? ` - ${escapeHtml(transaction.note)}` : ''}
            </div>
        </div>
        <div class="transaction-amount ${amountClass}">
            ${amountPrefix}$${formatPrice(Math.abs(transaction.amount))}
        </div>
    `;

    return item;
}

function setupForms() {
    // Deposit form
    const depositForm = document.getElementById('depositForm');
    if (depositForm) {
        depositForm.addEventListener('submit', async (e) => {
            e.preventDefault();
            
            const amount = parseFloat(document.getElementById('depositAmount').value);
            const note = document.getElementById('depositNote').value.trim();

            const errorEl = document.getElementById('depositAmountError');
            if (errorEl) {
                errorEl.classList.remove('show');
                errorEl.textContent = '';
            }

            if (!amount || amount <= 0) {
                if (errorEl) {
                    errorEl.textContent = 'Amount must be greater than 0';
                    errorEl.classList.add('show');
                }
                return;
            }

            const submitBtn = depositForm.querySelector('button[type="submit"]');
            submitBtn.disabled = true;
            submitBtn.textContent = 'Processing...';

            try {
                const response = await api.deposit(amount, note || null);

                if (response.ok) {
                    showToast('Success', 'Deposit successful!');
                    depositForm.reset();
                    await loadWallet();
                } else {
                    const data = await response.json();
                    showToast('Error', data.error || 'Failed to deposit');
                }
            } catch (error) {
                console.error('Error depositing:', error);
                showToast('Error', 'An error occurred. Please try again.');
            } finally {
                submitBtn.disabled = false;
                submitBtn.textContent = 'Deposit';
            }
        });
    }

    // Withdraw form
    const withdrawForm = document.getElementById('withdrawForm');
    if (withdrawForm) {
        withdrawForm.addEventListener('submit', async (e) => {
            e.preventDefault();
            
            const amount = parseFloat(document.getElementById('withdrawAmount').value);
            const note = document.getElementById('withdrawNote').value.trim();

            const errorEl = document.getElementById('withdrawAmountError');
            if (errorEl) {
                errorEl.classList.remove('show');
                errorEl.textContent = '';
            }

            if (!amount || amount <= 0) {
                if (errorEl) {
                    errorEl.textContent = 'Amount must be greater than 0';
                    errorEl.classList.add('show');
                }
                return;
            }

            const submitBtn = withdrawForm.querySelector('button[type="submit"]');
            submitBtn.disabled = true;
            submitBtn.textContent = 'Processing...';

            try {
                const response = await api.withdraw(amount, note || null);

                if (response.ok) {
                    showToast('Success', 'Withdrawal requested!');
                    withdrawForm.reset();
                    await loadWallet();
                } else {
                    const data = await response.json();
                    showToast('Error', data.error || 'Failed to withdraw');
                }
            } catch (error) {
                console.error('Error withdrawing:', error);
                showToast('Error', 'An error occurred. Please try again.');
            } finally {
                submitBtn.disabled = false;
                submitBtn.textContent = 'Withdraw';
            }
        });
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

init();

