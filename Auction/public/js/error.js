// Error page handler
const urlParams = new URLSearchParams(window.location.search);
const errorCode = urlParams.get('code') || '404';

const errorMessages = {
    '401': {
        title: 'Unauthorized',
        message: 'You need to be logged in to access this page.'
    },
    '403': {
        title: 'Forbidden',
        message: 'You don\'t have permission to access this resource.'
    },
    '404': {
        title: 'Page Not Found',
        message: 'The page you\'re looking for doesn\'t exist.'
    },
    '500': {
        title: 'Server Error',
        message: 'Something went wrong on our end. Please try again later.'
    }
};

const error = errorMessages[errorCode] || errorMessages['404'];

document.getElementById('errorCode').textContent = errorCode;
document.getElementById('errorTitle').textContent = error.title;
document.getElementById('errorMessage').textContent = error.message;

